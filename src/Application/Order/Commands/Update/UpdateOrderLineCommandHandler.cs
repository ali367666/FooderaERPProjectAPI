using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Orders.Services;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Dtos;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.OrderLines.Commands.Update;

public class UpdateOrderLineCommandHandler : IRequestHandler<UpdateOrderLineCommand, OrderResponse>
{
    private readonly IOrderLineRepository _orderLineRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IRecipeStockDeductionService _recipeStockDeductionService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateOrderLineCommandHandler> _logger;
    private readonly IMenuItemSetComponentRepository _setComponentRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ICompanySettingsRepository _companySettingsRepository;
    private readonly IDiscountRepository _discountRepository;

    public UpdateOrderLineCommandHandler(
        IOrderLineRepository orderLineRepository,
        IOrderRepository orderRepository,
        IRecipeStockDeductionService recipeStockDeductionService,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<UpdateOrderLineCommandHandler> logger,
        IMenuItemSetComponentRepository setComponentRepository,
        IMenuItemRepository menuItemRepository,
        ICompanySettingsRepository companySettingsRepository,
        IDiscountRepository discountRepository)
    {
        _discountRepository = discountRepository;
        _orderLineRepository = orderLineRepository;
        _orderRepository = orderRepository;
        _recipeStockDeductionService = recipeStockDeductionService;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
        _setComponentRepository = setComponentRepository;
        _menuItemRepository = menuItemRepository;
        _companySettingsRepository = companySettingsRepository;
    }

    /// <summary>
    /// The lowest price a line may be typed to without Pos.LowerPrice: the product's own price for this
    /// order (the same one adding the product charges), or the line's current price if that is lower.
    /// </summary>
    private async Task<decimal> GetPriceFloorAsync(
        OrderLine line, Domain.Entities.Order order, int companyId, CancellationToken cancellationToken)
    {
        var menuItem = await _menuItemRepository.GetByIdAsync(line.MenuItemId, companyId, cancellationToken) ?? line.MenuItem;
        var settings = await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);
        var standard = OrderLinePricing.ResolveUnitPrice(menuItem, order.IsDelivery, settings);
        return Math.Min(standard, line.UnitPrice);
    }

    public async Task<OrderResponse> Handle(UpdateOrderLineCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        _logger.LogInformation(
            "UpdateOrderLineCommand başladı. OrderLineId: {OrderLineId}, CompanyId: {CompanyId}",
            request.Request.Id,
            companyId);

        var line = await _orderLineRepository.GetByIdAsync(
            request.Request.Id,
            companyId,
            cancellationToken);

        if (line is null)
        {
            _logger.LogWarning(
                "OrderLine update olunmadı. Tapılmadı. OrderLineId: {OrderLineId}",
                request.Request.Id);

            throw new Exception("Order line tapılmadı.");
        }

        var order = await _orderRepository.GetByIdAsync(
            line.OrderId,
            companyId,
            cancellationToken);

        if (order is null)
        {
            _logger.LogWarning(
                "OrderLine update olunmadı. Sifariş tapılmadı. OrderId: {OrderId}",
                line.OrderId);

            throw new Exception("Sifariş tapılmadı.");
        }

        if (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Cancelled)
        {
            _logger.LogWarning(
                "OrderLine update olunmadı. Sifariş statusu uyğun deyil. OrderId: {OrderId}, Status: {Status}",
                order.Id,
                order.Status);

            throw new Exception("Bu sifarişin line-ı dəyişdirilə bilməz.");
        }

        OrderGuards.EnsureNotBillLocked(order);

        if (order.IsBanquet && (request.Request.UnitPrice.HasValue || request.Request.PriceType.HasValue))
            throw new BadRequestException("Banket sifarişində qiyməti dəyişmək olmaz.");

        var oldOrderLineValues = JsonSerializer.Serialize(new
        {
            line.Id,
            line.OrderId,
            line.MenuItemId,
            line.Quantity,
            line.UnitPrice,
            line.LineTotal,
            line.Note,
            line.PreparationType,
            line.Status
        });

        var oldOrderValues = JsonSerializer.Serialize(new
        {
            order.Id,
            order.Status,
            order.TotalAmount
        });

        var previousQuantity = line.Quantity;
        var newQuantity = request.Request.Quantity;

        // Once the kitchen started on a line the quantity can only go up: lowering it would leave food made but not billed
        // (removing the line is blocked for the same reason).
        if (newQuantity < previousQuantity
            && line.Status is OrderLineStatus.InPreparation or OrderLineStatus.Ready or OrderLineStatus.Served)
            throw new BadRequestException("Bu məhsul artıq hazırlanmağa başlayıb, miqdarı azaltmaq olmaz.");

        // SET component line: capped by the component's Limit (per set × set quantity).
        var parentLine = line.ParentLineId is null ? null : order.Lines.FirstOrDefault(x => x.Id == line.ParentLineId);
        if (parentLine is not null && newQuantity != previousQuantity)
        {
            var components = await _setComponentRepository.GetBySetMenuItemIdAsync(parentLine.MenuItemId, cancellationToken);
            var component = components.FirstOrDefault(x => x.ComponentMenuItemId == line.MenuItemId);
            if (component?.Limit is { } limit && newQuantity > limit * parentLine.Quantity)
                throw new Exception($"{line.MenuItem.Name}: bu SET-də ən çox {limit * parentLine.Quantity} ola bilər.");

            // Only raising a component can break the category cap (the set starts with every component in it, and the waiter lowers).
            if (newQuantity > previousQuantity
                && SetSelectionRules.FindCapViolation(parentLine, order.Lines, components, line.Id, newQuantity) is { } capViolation)
                throw new Application.Common.Exceptions.BadRequestException(capViolation);
        }
        var quantityChanged = newQuantity != previousQuantity;

        if (quantityChanged && line.IsStockDeducted)
        {
            await _recipeStockDeductionService.RestoreForOrderLineAsync(line, cancellationToken);
        }

        line.Quantity = newQuantity;
        line.Note = string.IsNullOrWhiteSpace(request.Request.Note)
            ? null
            : request.Request.Note.Trim();

        if (!string.IsNullOrWhiteSpace(request.Request.Status))
        {
            if (!Enum.TryParse<OrderLineStatus>(request.Request.Status, true, out var parsedStatus))
            {
                _logger.LogWarning(
                    "OrderLine update olunmadı. Status yanlışdır. OrderLineId: {OrderLineId}, Status: {Status}",
                    line.Id,
                    request.Request.Status);

                throw new Exception("Order line status düzgün deyil.");
            }

            line.Status = parsedStatus;
        }

        // A SET component is paid through its set — changing its quantity never gives it a price.
        decimal? chosenPrice = null;
        if (parentLine is null && request.Request.PriceType is { } priceType)
        {
            var item = line.MenuItem;
            chosenPrice = priceType switch
            {
                Domain.Enums.MenuItemPriceType.Price => item.Price,
                Domain.Enums.MenuItemPriceType.Station => item.StationPrice,
                Domain.Enums.MenuItemPriceType.Package => item.PackagePrice,
                Domain.Enums.MenuItemPriceType.Special1 => item.SpecialPrice1,
                Domain.Enums.MenuItemPriceType.Special2 => item.SpecialPrice2,
                Domain.Enums.MenuItemPriceType.Special3 => item.SpecialPrice3,
                Domain.Enums.MenuItemPriceType.Special4 => item.SpecialPrice4,
                Domain.Enums.MenuItemPriceType.Special5 => item.SpecialPrice5,
                _ => throw new Exception("Qiymət növü düzgün deyil.")
            };
            if (chosenPrice is null)
                throw new Exception("Bu məhsul üçün belə qiymət təyin edilməyib.");
        }

        // A typed price needs Pos.ChangePrice. Raising it is open to everyone who holds that; going
        // below the product's price (or the line's current price when that is already lower) also
        // needs Pos.LowerPrice.
        var typedPrice = parentLine is null && !chosenPrice.HasValue && request.Request.UnitPrice.HasValue
            && _currentUserService.HasPermission(Domain.Constants.AppPermissions.PosChangePrice)
                ? request.Request.UnitPrice
                : null;
        if (typedPrice is { } requested)
        {
            if (requested < 0)
                throw new BadRequestException("Qiymət mənfi ola bilməz.");

            var floor = await GetPriceFloorAsync(line, order, companyId, cancellationToken);
            if (requested < floor - 0.005m
                && !_currentUserService.HasPermission(Domain.Constants.AppPermissions.PosLowerPrice))
                throw new BadRequestException(
                    $"Qiyməti {floor:0.00} ₼-dən aşağı salmaq üçün icazəniz yoxdur.");
        }

        line.UnitPrice = parentLine is not null
            ? 0
            : chosenPrice.HasValue
                ? chosenPrice.Value
                : typedPrice ?? line.UnitPrice;

        if (_currentUserService.HasPermission(Domain.Constants.AppPermissions.DiscountApply))
        {
            if (request.Request.IsGift.HasValue && request.Request.IsGift.Value != line.IsGift)
            {
                line.IsGift = request.Request.IsGift.Value;
                // Who gave the gift, and when — for the gifts report.
                line.GiftedByUserId = line.IsGift ? _currentUserService.UserId : null;
                line.GiftedAtUtc = line.IsGift ? DateTime.UtcNow : null;
            }
            if (request.Request.DiscountAmount.HasValue)
            {
                var wanted = Math.Max(0, request.Request.DiscountAmount.Value);
                if (wanted > 0 && wanted != line.DiscountAmount
                    && (await _discountRepository.GetDiscountExcludedMenuItemIdsAsync(companyId, new[] { line.MenuItemId }, cancellationToken)).Contains(line.MenuItemId))
                    throw new BadRequestException($"{line.MenuItem.Name} endirimdə iştirak etmir.");
                line.DiscountAmount = wanted;
            }
        }

        line.LineTotal = OrderLinePricing.ComputeLineTotal(line);

        if (quantityChanged)
        {
            await _recipeStockDeductionService.DeductForOrderLineAsync(line, cancellationToken);
        }

        if (line.MenuItem.IsSet && line.MenuItem.SetComponents.Count > 0)
        {
            var oldChildren = order.Lines.Where(x => x.ParentLineId == line.Id).ToList();
            foreach (var oldChild in oldChildren)
            {
                await _recipeStockDeductionService.RestoreForOrderLineAsync(oldChild, cancellationToken);
                _orderLineRepository.Delete(oldChild);
                order.Lines.Remove(oldChild);
            }

            foreach (var component in line.MenuItem.SetComponents)
            {
                var childLine = new OrderLine
                {
                    OrderId = order.Id,
                    MenuItemId = component.ComponentMenuItemId,
                    Quantity = component.Quantity * line.Quantity,
                    UnitPrice = 0,
                    LineTotal = 0,
                    PreparationType = component.ComponentMenuItem.PreparationType,
                    Status = component.ComponentMenuItem.PreparationType == PreparationType.None
                        ? OrderLineStatus.Ready
                        : OrderLineStatus.Pending,
                    CompanyId = companyId,
                    ParentLine = line
                };
                await _orderLineRepository.AddAsync(childLine, cancellationToken);
                order.Lines.Add(childLine);
                await _recipeStockDeductionService.DeductForOrderLineAsync(childLine, cancellationToken);
            }
        }

        var subtotal = order.Lines
            .DistinctBy(x => x.Id)
            .Where(x => x.Status != OrderLineStatus.Cancelled)
            .Sum(x => x.Id == line.Id ? line.LineTotal : x.LineTotal);
        order.TotalAmount = Math.Max(0, subtotal - order.DiscountAmount);

        _orderLineRepository.Update(line);
        _orderRepository.Update(order);

        await _orderRepository.SaveChangesAsync(cancellationToken);

        var newOrderLineValues = JsonSerializer.Serialize(new
        {
            line.Id,
            line.OrderId,
            line.MenuItemId,
            line.Quantity,
            line.UnitPrice,
            line.LineTotal,
            line.Note,
            line.PreparationType,
            line.Status
        });

        var newOrderValues = JsonSerializer.Serialize(new
        {
            order.Id,
            order.Status,
            order.TotalAmount
        });

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "OrderLine",
                    EntityId = line.Id.ToString(),
                    ActionType = "Update",
                    OldValues = oldOrderLineValues,
                    NewValues = newOrderLineValues,
                    Message = $"OrderLine yeniləndi. OrderLineId: {line.Id}, OrderId: {line.OrderId}, YeniSay: {line.Quantity}, YeniStatus: {line.Status}, YeniMəbləğ: {line.LineTotal}",
                    IsSuccess = true
                },
                cancellationToken);

            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Order",
                    EntityId = order.Id.ToString(),
                    ActionType = "Update",
                    OldValues = oldOrderValues,
                    NewValues = newOrderValues,
                    Message = $"Order yeniləndi. OrderId: {order.Id}, YeniTotalAmount: {order.TotalAmount}, Status: {order.Status}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "UpdateOrderLine audit logları yazıldı. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
                line.Id,
                order.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "UpdateOrderLine audit log yazılarkən xəta baş verdi. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
                line.Id,
                order.Id);
        }

        var updatedOrder = await _orderRepository.GetByIdAsync(
            order.Id,
            companyId,
            cancellationToken);

        if (updatedOrder is null)
        {
            _logger.LogWarning(
                "Yenilənmiş sifariş tapılmadı. OrderId: {OrderId}",
                order.Id);

            throw new Exception("Yenilənmiş sifariş tapılmadı.");
        }

        _logger.LogInformation(
            "OrderLine uğurla yeniləndi. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
            line.Id,
            order.Id);

        return new OrderResponse
        {
            Id = updatedOrder.Id,
            CompanyId = updatedOrder.CompanyId,
            OrderNumber = updatedOrder.OrderNumber,
            RestaurantId = updatedOrder.RestaurantId,
            RestaurantName = updatedOrder.Restaurant?.Name,
            TableId = updatedOrder.TableId,
            TableName = updatedOrder.Table?.Name,
            WaiterId = updatedOrder.WaiterId,
            WaiterName = updatedOrder.Waiter != null
                ? $"{updatedOrder.Waiter.FirstName} {updatedOrder.Waiter.LastName}"
                : null,
            Status = updatedOrder.Status.ToString(),
            Note = updatedOrder.Note,
            GuestCount = updatedOrder.GuestCount,
            CounterpartyId = updatedOrder.CounterpartyId,
            CounterpartyName = updatedOrder.Counterparty?.Name,
            CounterpartyDebtAmount = updatedOrder.Counterparty?.CurrentDebtAmount,
            OpenedAt = updatedOrder.OpenedAt,
            ClosedAt = updatedOrder.ClosedAt,
            TotalAmount = updatedOrder.TotalAmount,
            DiscountCode = updatedOrder.DiscountCode,
            DiscountAmount = updatedOrder.DiscountAmount,
            TableHourlyRate = updatedOrder.Table?.HourlyRate,
            TableRentalStartedAt = updatedOrder.TableRentalStartedAt,
            TableRentalStoppedAt = updatedOrder.TableRentalStoppedAt,
            TableRentalPausedAt = updatedOrder.TableRentalPausedAt,
            TableRentalAmount = updatedOrder.TableRentalAmount,
            HoldUntilUtc = updatedOrder.HoldUntilUtc,
            BillPrintedAt = updatedOrder.BillPrintedAt,
            IsBillLocked = updatedOrder.IsBillLocked,
            IsDelivery = updatedOrder.IsDelivery,
            IsBanquet = updatedOrder.IsBanquet,
            DeliveryAddress = updatedOrder.DeliveryAddress,
            DeliveryPhone = updatedOrder.DeliveryPhone,
            DeliveryDriverEmployeeId = updatedOrder.DeliveryDriverEmployeeId,
            DeliveryDriverName = updatedOrder.DeliveryDriverEmployee != null ? $"{updatedOrder.DeliveryDriverEmployee.FirstName} {updatedOrder.DeliveryDriverEmployee.LastName}" : null,
            Lines = updatedOrder.Lines.DistinctBy(x => x.Id).Select(x => new OrderLineResponse
            {
                Id = x.Id,
                MenuItemId = x.MenuItemId,
                MenuItemName = x.MenuItem.Name,
                MenuItemType = x.MenuItem.PreparationType.ToString(),
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                LineTotal = x.LineTotal,
                HoldUntilUtc = x.HoldUntilUtc,
                KitchenPrintedAt = x.KitchenPrintedAt,
                TimeBasedStartedAt = x.TimeBasedStartedAt,
                TimeBasedStoppedAt = x.TimeBasedStoppedAt,
                IsTimeBased = x.MenuItem.IsTimeBased,
                IsWeightBased = Application.Common.Helpers.OrderLinePricing.IsWeightBased(x.MenuItem.UnitId),
                IsGift = x.IsGift,
                DiscountAmount = x.DiscountAmount,
                PreparationType = x.PreparationType,
                Note = x.Note,
                Status = x.Status.ToString(),
                ParentLineId = x.ParentLineId
            }).ToList()
        };
    }
}