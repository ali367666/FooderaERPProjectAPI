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
    private readonly IOrderCancellationRepository _cancellationRepository;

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
        IDiscountRepository discountRepository,
        IOrderCancellationRepository cancellationRepository)
    {
        _cancellationRepository = cancellationRepository;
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
        // A line sold in a size is priced by that size.
        var standard = line.MenuItemVariantId is not null && menuItem.Variants.FirstOrDefault(v => v.Id == line.MenuItemVariantId) is { } size
            ? size.Price
            : OrderLinePricing.ResolveUnitPrice(menuItem, order.IsDelivery, settings);
        return Math.Min(standard, line.UnitPrice);
    }

    private static bool IsAtKitchen(OrderLine line) =>
        line.Status != OrderLineStatus.Cancelled
        && (line.KitchenPrintedAt is not null
            || line.Status is OrderLineStatus.InPreparation or OrderLineStatus.Served
            || (line.Status == OrderLineStatus.Ready && line.PreparationType != PreparationType.None));

    private static OrderLineStatus NewStatus(PreparationType preparation) =>
        preparation == PreparationType.None ? OrderLineStatus.Ready : OrderLineStatus.Pending;

    /// <summary>A set's pick for another number of sets; a pick never rounds away to nothing.</summary>
    private static int Scale(int quantity, int sets, int previousSets) =>
        Math.Max(1, (int)Math.Round(quantity * (decimal)sets / previousSets, MidpointRounding.AwayFromZero));

    /// <summary>A second, unsent line like <paramref name="source"/> (a set with the same picks) for the added quantity.</summary>
    private async Task AddExtraAsync(Domain.Entities.Order order, OrderLine source, int quantity, CancellationToken cancellationToken)
    {
        var extra = new OrderLine
        {
            OrderId = source.OrderId,
            MenuItemId = source.MenuItemId,
            MenuItem = source.MenuItem,
            MenuItemVariantId = source.MenuItemVariantId,
            VariantName = source.VariantName,
            VariantFactor = source.VariantFactor,
            Quantity = quantity,
            UnitPrice = source.UnitPrice,
            Note = source.Note,
            IsGift = source.IsGift,
            GiftedByUserId = source.GiftedByUserId,
            GiftedAtUtc = source.GiftedAtUtc,
            PreparationType = source.PreparationType,
            Status = NewStatus(source.PreparationType),
            CompanyId = source.CompanyId
        };
        extra.LineTotal = OrderLinePricing.ComputeLineTotal(extra);

        var picks = order.Lines
            .Where(x => x.ParentLineId == source.Id && x.Status != OrderLineStatus.Cancelled)
            .Distinct()
            .ToList();

        await _orderLineRepository.AddAsync(extra, cancellationToken);
        order.Lines.Add(extra);
        await _recipeStockDeductionService.DeductForOrderLineAsync(extra, cancellationToken);

        foreach (var pick in picks)
        {
            var child = new OrderLine
            {
                OrderId = pick.OrderId,
                MenuItemId = pick.MenuItemId,
                MenuItem = pick.MenuItem,
                Quantity = Scale(pick.Quantity, quantity, source.Quantity),
                PreparationType = pick.PreparationType,
                Status = NewStatus(pick.PreparationType),
                CompanyId = pick.CompanyId,
                ParentLine = extra
            };
            await _orderLineRepository.AddAsync(child, cancellationToken);
            order.Lines.Add(child);
            await _recipeStockDeductionService.DeductForOrderLineAsync(child, cancellationToken);
        }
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

            throw new NotFoundException("Order line tapılmadı.");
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

            throw new NotFoundException("Sifariş tapılmadı.");
        }

        if (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Cancelled)
        {
            _logger.LogWarning(
                "OrderLine update olunmadı. Sifariş statusu uyğun deyil. OrderId: {OrderId}, Status: {Status}",
                order.Id,
                order.Status);

            throw new BadRequestException("Bu sifarişin line-ı dəyişdirilə bilməz.");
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

        // Without Pos.EditProductInSale a confirmed line can only get more of itself; anything else about it stays.
        var onlyMore = !_currentUserService.HasPermission(Domain.Constants.AppPermissions.PosEditProductInSale)
            && OrderLineConfirmation.IsConfirmed(order, line);
        if (onlyMore && (newQuantity <= previousQuantity
                || line.ParentLineId is not null || line.MenuItem.IsTimeBased || OrderLinePricing.IsWeightBased(line.MenuItem.UnitId)
                || (request.Request.Note is { } typed && typed.Trim() != (line.Note ?? ""))
                || !string.IsNullOrWhiteSpace(request.Request.Status)
                || request.Request.PriceType.HasValue
                || (request.Request.IsGift.HasValue && request.Request.IsGift.Value != line.IsGift)
                || (request.Request.DiscountAmount.HasValue && request.Request.DiscountAmount.Value != line.DiscountAmount)))
            throw new BadRequestException("Təsdiqlənmiş məhsulu dəyişmək üçün icazəniz yoxdur, yalnız miqdarını artıra bilərsiniz.");

        // Once the kitchen started on a line the quantity can only go up: lowering it would leave food made but not billed
        // (removing the line is blocked for the same reason).
        if (newQuantity < previousQuantity
            && (line.Status is OrderLineStatus.InPreparation or OrderLineStatus.Served
                || (line.Status == OrderLineStatus.Ready && line.PreparationType != PreparationType.None))
            && ((await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken))?.KitchenApprovalRequired ?? false))
            throw new BadRequestException("Bu məhsul artıq hazırlanmağa başlayıb, miqdarı azaltmaq olmaz.");

        // Taking some of what the kitchen already has is a cancellation: it needs a reason, goes to the cancellations report,
        // and its slip is printed for the kitchen and the cashier.
        if (newQuantity < previousQuantity && line.Status != OrderLineStatus.Cancelled
            && (IsAtKitchen(line) || order.Lines.Any(x => x.ParentLineId == line.Id && IsAtKitchen(x))))
        {
            var cancelReason = OrderCancellations.Clean(request.Request.CancelReason);
            if (cancelReason is null)
                throw new BadRequestException("Mətbəxə göndərilmiş məhsulun miqdarını azaltmaq üçün ləğv səbəbi seçin.");

            var removed = previousQuantity - newQuantity;
            await _cancellationRepository.AddAsync(
                OrderCancellations.ForLineQuantity(order, line, removed, Math.Round(line.LineTotal * removed / previousQuantity, 2),
                    cancelReason, request.Request.CancelNote, _currentUserService.UserId),
                cancellationToken);
        }

        // SET component line: capped by the component's Limit (per set × set quantity).
        var parentLine = line.ParentLineId is null ? null : order.Lines.FirstOrDefault(x => x.Id == line.ParentLineId);
        if (parentLine is not null && newQuantity != previousQuantity)
        {
            var components = await _setComponentRepository.GetBySetMenuItemIdAsync(parentLine.MenuItemId, cancellationToken);
            var component = components.FirstOrDefault(x => x.ComponentMenuItemId == line.MenuItemId);
            if (component?.Limit is { } limit && newQuantity > limit * parentLine.Quantity)
                throw new BadRequestException($"{line.MenuItem.Name}: bu SET-də ən çox {limit * parentLine.Quantity} ola bilər.");

            // Only raising a component can break the category cap (the set starts with every component in it, and the waiter lowers).
            if (newQuantity > previousQuantity
                && SetSelectionRules.FindCapViolation(parentLine, order.Lines, components, line.Id, newQuantity) is { } capViolation)
                throw new Application.Common.Exceptions.BadRequestException(capViolation);
        }
        // What the kitchen already has stays as it was sent; more of it goes on a new line, so only the extra is printed.
        // A weighed or timed line is not "more portions", it is corrected where it is.
        var extraQuantity = 0;
        if (parentLine is null && newQuantity > previousQuantity
            && !line.MenuItem.IsTimeBased && !OrderLinePricing.IsWeightBased(line.MenuItem.UnitId)
            && (onlyMore || IsAtKitchen(line) || order.Lines.Any(x => x.ParentLineId == line.Id && IsAtKitchen(x))))
        {
            extraQuantity = newQuantity - previousQuantity;
            newQuantity = previousQuantity;
        }
        var quantityChanged = newQuantity != previousQuantity;

        if (quantityChanged && line.IsStockDeducted)
        {
            await _recipeStockDeductionService.RestoreForOrderLineAsync(line, cancellationToken);
        }

        line.Quantity = newQuantity;
        // No note in the request leaves it as it is (a quantity or price change sends none); an empty one clears it.
        if (request.Request.Note is { } note)
            line.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

        if (!string.IsNullOrWhiteSpace(request.Request.Status))
        {
            if (!Enum.TryParse<OrderLineStatus>(request.Request.Status, true, out var parsedStatus))
            {
                _logger.LogWarning(
                    "OrderLine update olunmadı. Status yanlışdır. OrderLineId: {OrderLineId}, Status: {Status}",
                    line.Id,
                    request.Request.Status);

                throw new BadRequestException("Order line status düzgün deyil.");
            }

            line.Status = parsedStatus;
        }

        // A SET component is paid through its set — changing its quantity never gives it a price.
        decimal? chosenPrice = null;
        if (parentLine is null && request.Request.PriceType is { } priceType)
        {
            if (line.MenuItemVariantId is not null)
                throw new BadRequestException("Ölçülü məhsulun qiyməti ölçüsü ilə müəyyən olunur, qiymət növü dəyişmir.");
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
                _ => throw new BadRequestException("Qiymət növü düzgün deyil.")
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

        // A set's lines hold what the waiter picked, so they are never rebuilt from the set's recipe: only a new
        // number of sets moves them, and each pick moves with it.
        if (quantityChanged)
        {
            foreach (var child in order.Lines.Where(x => x.ParentLineId == line.Id && x.Status != OrderLineStatus.Cancelled).ToList())
            {
                await _recipeStockDeductionService.RestoreForOrderLineAsync(child, cancellationToken);
                child.Quantity = Scale(child.Quantity, newQuantity, previousQuantity);
                // The kitchen has to hear of the new number.
                child.Status = NewStatus(child.PreparationType);
                child.KitchenPrintedAt = null;
                await _recipeStockDeductionService.DeductForOrderLineAsync(child, cancellationToken);
            }
        }

        if (extraQuantity > 0)
            await AddExtraAsync(order, line, extraQuantity, cancellationToken);

        // Distinct, not by id: lines added just now have none yet.
        var subtotal = order.Lines
            .Distinct()
            .Where(x => x.Status != OrderLineStatus.Cancelled)
            .Sum(x => x.Id == line.Id ? line.LineTotal : x.LineTotal);
        OrderTotals.Apply(order, subtotal);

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
                    Message = $"Sifariş sətri yeniləndi. Sətir: {line.Id}, Sifariş: {line.OrderId}, Yeni say: {line.Quantity}, Yeni status: {AzerbaijaniNames.Value(line.Status)}, Yeni məbləğ: {line.LineTotal}",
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
                    Message = $"Sifariş yeniləndi. Sifariş: {order.Id}, Yeni ümumi məbləğ: {order.TotalAmount}, Status: {AzerbaijaniNames.Value(order.Status)}",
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

            throw new NotFoundException("Yenilənmiş sifariş tapılmadı.");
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
            ServiceChargeAmount = updatedOrder.ServiceChargeAmount,
            ServiceChargePercent = updatedOrder.ServiceChargePercent,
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
                MenuItemName = x.DisplayName,
                MenuItemType = x.MenuItem.PreparationType.ToString(),
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                LineTotal = x.LineTotal,
                HoldUntilUtc = x.HoldUntilUtc,
                KitchenPrintedAt = x.KitchenPrintedAt,
                ConfirmedAt = x.ConfirmedAt,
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