using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Dtos;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.OrderLines.Commands.Add;

public class AddOrderLineCommandHandler : IRequestHandler<AddOrderLineCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IOrderLineRepository _orderLineRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRecipeStockDeductionService _recipeStockDeductionService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<AddOrderLineCommandHandler> _logger;
    private readonly ICompanySettingsRepository _companySettingsRepository;

    public AddOrderLineCommandHandler(
        IOrderRepository orderRepository,
        IOrderLineRepository orderLineRepository,
        IMenuItemRepository menuItemRepository,
        IRecipeStockDeductionService recipeStockDeductionService,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<AddOrderLineCommandHandler> logger,
        ICompanySettingsRepository companySettingsRepository)
    {
        _orderRepository = orderRepository;
        _orderLineRepository = orderLineRepository;
        _menuItemRepository = menuItemRepository;
        _recipeStockDeductionService = recipeStockDeductionService;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
        _companySettingsRepository = companySettingsRepository;
    }

    public async Task<OrderResponse> Handle(AddOrderLineCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        _logger.LogInformation(
            "AddOrderLineCommand başladı. OrderId: {OrderId}, MenuItemId: {MenuItemId}, CompanyId: {CompanyId}",
            request.Request.OrderId,
            request.Request.MenuItemId,
            companyId);

        var order = await _orderRepository.GetByIdAsync(
            request.Request.OrderId,
            companyId,
            cancellationToken);

        if (order is null)
        {
            _logger.LogWarning(
                "OrderLine əlavə olunmadı. Sifariş tapılmadı. OrderId: {OrderId}",
                request.Request.OrderId);

            throw new NotFoundException("Sifariş tapılmadı.");
        }

        if (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Cancelled)
        {
            _logger.LogWarning(
                "OrderLine əlavə olunmadı. Sifarişə məhsul əlavə etmək olmaz. OrderId: {OrderId}, Status: {Status}",
                order.Id,
                order.Status);

            throw new BadRequestException("Bu sifarişə məhsul əlavə etmək olmaz.");
        }

        OrderGuards.EnsureNotBillLocked(order);

        var menuItem = await _menuItemRepository.GetByIdAsync(
            request.Request.MenuItemId,
            companyId,
            cancellationToken);

        if (menuItem is null)
        {
            _logger.LogWarning(
                "OrderLine əlavə olunmadı. MenuItem tapılmadı. MenuItemId: {MenuItemId}",
                request.Request.MenuItemId);

            throw new NotFoundException("MenuItem tapılmadı.");
        }

        if (!menuItem.IsSoldIn(order.RestaurantId))
            throw new BadRequestException("Bu məhsul bu filialın menyusunda yoxdur.");

        var oldOrderValues = JsonSerializer.Serialize(new
        {
            order.Id,
            order.Status,
            order.TotalAmount
        });

        // Delivery orders (the restaurant's own courier delivery, not third-party Wolt/Bolt/189)
        // price from the item's Package price when one is configured, falling back like normal.
        var settings = await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);
        // A banquet order sells only banquet-menu products, always at the banquet price.
        if (order.IsBanquet && menuItem.BanquetPrice is null)
            throw new BadRequestException("Bu məhsul banket menyusunda yoxdur.");
        // A product sold in sizes is always sold in one of them, at that size's price.
        MenuItemVariant? variant = null;
        if (menuItem.HasVariants)
        {
            variant = menuItem.Variants.FirstOrDefault(v => v.IsActive && v.Id == request.Request.MenuItemVariantId)
                ?? throw new BadRequestException("Bu məhsul ölçülərlə satılır: ölçünü seçin.");
        }

        var effectivePrice = order.IsBanquet
            ? menuItem.BanquetPrice!.Value
            : variant?.Price ?? OrderLinePricing.ResolveUnitPrice(menuItem, order.IsDelivery, settings);
        var quantity = menuItem.IsTimeBased ? 1 : request.Request.Quantity;

        // The same product tapped again raises the quantity of its line instead of adding another one, as long as that
        // line is still a plain one the kitchen has not got yet. What the kitchen has stays as sent, so more of it goes
        // on a new line; sets, weighed and timed products, and lines with a note, hold, gift or discount stay apart.
        var mergeTarget = FindMergeableLine(order, menuItem, variant, effectivePrice, request.Request);
        if (mergeTarget is not null)
        {
            var oldLineValues = JsonSerializer.Serialize(new
            {
                mergeTarget.Id,
                mergeTarget.Quantity,
                mergeTarget.LineTotal
            });

            if (mergeTarget.IsStockDeducted)
                await _recipeStockDeductionService.RestoreForOrderLineAsync(mergeTarget, cancellationToken);
            mergeTarget.Quantity += quantity;
            mergeTarget.LineTotal = OrderLinePricing.ComputeLineTotal(mergeTarget);
            await _recipeStockDeductionService.DeductForOrderLineAsync(mergeTarget, cancellationToken);

            var mergedSubtotal = order.Lines
                .DistinctBy(x => x.Id)
                .Where(x => x.Status != OrderLineStatus.Cancelled)
                .Sum(x => x.LineTotal);
            OrderTotals.Apply(order, mergedSubtotal);

            _orderRepository.Update(order);
            await _orderRepository.SaveChangesAsync(cancellationToken);

            try
            {
                await _auditLogService.LogAsync(
                    new AuditLogEntry
                    {
                        EntityName = "OrderLine",
                        EntityId = mergeTarget.Id.ToString(),
                        ActionType = "Update",
                        OldValues = oldLineValues,
                        NewValues = JsonSerializer.Serialize(new { mergeTarget.Id, mergeTarget.Quantity, mergeTarget.LineTotal }),
                        Message = $"Sifarişdəki sətrin sayı artırıldı. Sətir: {mergeTarget.Id}, Sifariş: {order.Id}, Məhsul: {mergeTarget.DisplayName}, Say: {mergeTarget.Quantity}",
                        IsSuccess = true
                    },
                    cancellationToken);
            }
            catch (Exception auditEx)
            {
                _logger.LogError(
                    auditEx,
                    "AddOrderLine (birləşdirmə) audit log yazılarkən xəta baş verdi. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
                    mergeTarget.Id,
                    order.Id);
            }

            var mergedOrder = await _orderRepository.GetByIdAsync(order.Id, companyId, cancellationToken)
                ?? throw new NotFoundException("Yenilənmiş sifariş tapılmadı.");
            return ToResponse(mergedOrder);
        }

        var orderLine = new OrderLine
        {
            OrderId = order.Id,
            MenuItemId = menuItem.Id,
            MenuItem = menuItem,
            Quantity = quantity,
            UnitPrice = effectivePrice,
            MenuItemVariantId = variant?.Id,
            VariantName = variant?.Name,
            VariantFactor = variant?.Factor ?? 1m,
            Note = request.Request.Note,
            PreparationType = menuItem.PreparationType,
            Status = menuItem.PreparationType == PreparationType.None
                ? OrderLineStatus.Ready
                : OrderLineStatus.Pending,
            CompanyId = companyId,
            HoldUntilUtc = request.Request.HoldMinutes is > 0
                ? DateTime.UtcNow.AddMinutes(request.Request.HoldMinutes.Value)
                : null
        };
        orderLine.LineTotal = OrderLinePricing.ComputeLineTotal(orderLine);

        await _orderLineRepository.AddAsync(orderLine, cancellationToken);
        order.Lines.Add(orderLine);
        await _recipeStockDeductionService.DeductForOrderLineAsync(orderLine, cancellationToken);

        if (menuItem.IsSet && menuItem.SetComponents.Count > 0)
        {
            // What this branch does not sell is not part of the set here.
            foreach (var component in menuItem.SetComponents.Where(c => c.ComponentMenuItem.IsSoldIn(order.RestaurantId)))
            {
                var childQuantity = component.Quantity * request.Request.Quantity;
                var childLine = new OrderLine
                {
                    OrderId = order.Id,
                    MenuItemId = component.ComponentMenuItemId,
                    Quantity = childQuantity,
                    UnitPrice = 0,
                    LineTotal = 0,
                    PreparationType = component.ComponentMenuItem.PreparationType,
                    Status = component.ComponentMenuItem.PreparationType == PreparationType.None
                        ? OrderLineStatus.Ready
                        : OrderLineStatus.Pending,
                    CompanyId = companyId,
                    ParentLine = orderLine
                };
                await _orderLineRepository.AddAsync(childLine, cancellationToken);
                order.Lines.Add(childLine);
                await _recipeStockDeductionService.DeductForOrderLineAsync(childLine, cancellationToken);
            }
        }

        var subtotal = order.Lines
            .DistinctBy(x => x.Id)
            .Where(x => x.Status != OrderLineStatus.Cancelled)
            .Sum(x => x.LineTotal);
        OrderTotals.Apply(order, subtotal);

        _orderRepository.Update(order);

        await _orderRepository.SaveChangesAsync(cancellationToken);

        var newOrderLineValues = JsonSerializer.Serialize(new
        {
            orderLine.Id,
            orderLine.OrderId,
            orderLine.MenuItemId,
            orderLine.Quantity,
            orderLine.UnitPrice,
            orderLine.LineTotal,
            orderLine.Note,
            orderLine.PreparationType,
            orderLine.Status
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
                    EntityId = orderLine.Id.ToString(),
                    ActionType = "Create",
                    NewValues = newOrderLineValues,
                    Message = $"Sifarişə sətir əlavə edildi. Sətir: {orderLine.Id}, Sifariş: {orderLine.OrderId}, Məhsul: {orderLine.DisplayName}, Say: {orderLine.Quantity}, Hazırlanma növü: {AzerbaijaniNames.Value(orderLine.PreparationType)}, Status: {AzerbaijaniNames.Value(orderLine.Status)}",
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
                    Message = $"Sifariş yeniləndi. Sifariş: {order.Id}, Ümumi məbləğ: {order.TotalAmount}, Status: {AzerbaijaniNames.Value(order.Status)}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "AddOrderLine audit logları yazıldı. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
                orderLine.Id,
                order.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "AddOrderLine audit log yazılarkən xəta baş verdi. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
                orderLine.Id,
                order.Id);
        }

        var updatedOrder = await _orderRepository.GetByIdAsync(order.Id, companyId, cancellationToken);

        if (updatedOrder is null)
        {
            _logger.LogWarning(
                "Yenilənmiş sifariş tapılmadı. OrderId: {OrderId}",
                order.Id);

            throw new NotFoundException("Yenilənmiş sifariş tapılmadı.");
        }

        _logger.LogInformation(
            "OrderLine uğurla əlavə olundu. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
            orderLine.Id,
            order.Id);

        return ToResponse(updatedOrder);
    }

    /// <summary>
    /// The line a repeated tap of the same product adds to: a plain, unsent line of that product in that size at that
    /// price. Null when there is none, and the tap then adds a new line.
    /// </summary>
    private static OrderLine? FindMergeableLine(
        Domain.Entities.Order order, MenuItem menuItem, MenuItemVariant? variant, decimal unitPrice, AddOrderLineRequest request)
    {
        if (menuItem.IsSet || menuItem.IsTimeBased || OrderLinePricing.IsWeightBased(menuItem.UnitId))
            return null;
        if (!string.IsNullOrWhiteSpace(request.Note) || request.HoldMinutes is > 0)
            return null;

        var lines = order.Lines.DistinctBy(x => x.Id).ToList();
        return lines.LastOrDefault(x =>
            x.MenuItemId == menuItem.Id
            && x.MenuItemVariantId == variant?.Id
            && x.ParentLineId is null
            && !lines.Any(c => c.ParentLineId == x.Id)
            && x.UnitPrice == unitPrice
            && !x.IsGift
            && x.DiscountAmount == 0
            && string.IsNullOrWhiteSpace(x.Note)
            && x.HoldUntilUtc is null
            && x.KitchenPrintedAt is null
            && x.ConfirmedAt is null
            && (x.Status == OrderLineStatus.Pending
                || (x.Status == OrderLineStatus.Ready && x.PreparationType == PreparationType.None)));
    }

    private static OrderResponse ToResponse(Domain.Entities.Order updatedOrder)
    {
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