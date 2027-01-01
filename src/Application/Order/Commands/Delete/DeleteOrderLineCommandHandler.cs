using Application.Common.Exceptions;
using Application.Common.Helpers;
using System.Text.Json;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.OrderLines.Commands.Delete;

public class DeleteOrderLineCommandHandler : IRequestHandler<DeleteOrderLineCommand, OrderResponse>
{
    private readonly IOrderLineRepository _orderLineRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IRecipeStockDeductionService _recipeStockDeductionService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly IOrderCancellationRepository _cancellationRepository;
    private readonly ILogger<DeleteOrderLineCommandHandler> _logger;
    private readonly ICompanySettingsRepository _settingsRepository;

    public DeleteOrderLineCommandHandler(
        IOrderLineRepository orderLineRepository,
        IOrderRepository orderRepository,
        IRecipeStockDeductionService recipeStockDeductionService,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        IOrderCancellationRepository cancellationRepository,
        ILogger<DeleteOrderLineCommandHandler> logger,
        ICompanySettingsRepository settingsRepository)
    {
        _settingsRepository = settingsRepository;
        _orderLineRepository = orderLineRepository;
        _orderRepository = orderRepository;
        _recipeStockDeductionService = recipeStockDeductionService;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _cancellationRepository = cancellationRepository;
        _logger = logger;
    }

    public async Task<OrderResponse> Handle(DeleteOrderLineCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        _logger.LogInformation(
            "DeleteOrderLineCommand başladı. OrderLineId: {OrderLineId}, CompanyId: {CompanyId}",
            request.Id,
            companyId);

        var line = await _orderLineRepository.GetByIdAsync(
            request.Id,
            companyId,
            cancellationToken);

        if (line is null)
        {
            _logger.LogWarning(
                "OrderLine silinmədi. Tapılmadı. OrderLineId: {OrderLineId}",
                request.Id);

            throw new NotFoundException("Order line tapılmadı.");
        }

        var order = await _orderRepository.GetByIdAsync(
            line.OrderId,
            companyId,
            cancellationToken);

        if (order is null)
        {
            _logger.LogWarning(
                "OrderLine silinmədi. Sifariş tapılmadı. OrderId: {OrderId}",
                line.OrderId);

            throw new NotFoundException("Sifariş tapılmadı.");
        }

        if (order.Status == OrderStatus.Paid || order.Status == OrderStatus.Cancelled)
        {
            _logger.LogWarning(
                "OrderLine silinmədi. Sifariş statusu uyğun deyil. OrderId: {OrderId}, Status: {Status}",
                order.Id,
                order.Status);

            throw new BadRequestException("Bu sifarişin line-ı silinə bilməz.");
        }

        OrderGuards.EnsureNotBillLocked(order);

        if (!_currentUserService.HasPermission(Domain.Constants.AppPermissions.PosDeleteProductInSale)
            && OrderLineConfirmation.IsConfirmed(order, line))
            throw new BadRequestException("Təsdiqlənmiş məhsulu silmək üçün icazəniz yoxdur.");

        // A ready-made product (a cola) is "ready" from the start: that is no work the kitchen did.
        var kitchenRequired = (await _settingsRepository.GetByCompanyIdAsync(companyId, cancellationToken))?.KitchenApprovalRequired ?? false;
        if (kitchenRequired
            && (line.Status is OrderLineStatus.InPreparation or OrderLineStatus.Served
                || (line.Status == OrderLineStatus.Ready && line.PreparationType != PreparationType.None)))
        {
            _logger.LogWarning(
                "OrderLine silinmədi. Məhsul artıq hazırlanmağa başlayıb. OrderLineId: {OrderLineId}, Status: {Status}",
                line.Id,
                line.Status);

            throw new BadRequestException("Bu məhsul artıq hazırlanmağa başlayıb, sifarişdən çıxarıla bilməz.");
        }

        // Every removal lands in the cancellations report. A product already sent to the kitchen
        // needs a reason; one removed before that (a mis-tap) is logged without asking.
        // A set reached the kitchen when any part of it did: its stations are told part by part.
        var sentParts = order.Lines.DistinctBy(x => x.Id)
            .Where(x => x.ParentLineId == line.Id && x.KitchenPrintedAt is not null).ToList();
        var beforeKitchen = line.KitchenPrintedAt is null && sentParts.Count == 0;
        var reason = OrderCancellations.Clean(request.Reason);
        if (reason is null && !beforeKitchen)
            throw new BadRequestException("Mətbəxə göndərilmiş məhsulu silmək üçün ləğv səbəbi seçin.");
        await _cancellationRepository.AddAsync(
            OrderCancellations.ForLine(order, line, reason ?? OrderCancellations.RemovedBeforeKitchenReason,
                request.Note, beforeKitchen, _currentUserService.UserId),
            cancellationToken);
        foreach (var part in sentParts)
            await _cancellationRepository.AddAsync(
                OrderCancellations.ForSetPart(order, line, part, reason!, request.Note, _currentUserService.UserId),
                cancellationToken);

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

        if (line.Status != OrderLineStatus.Cancelled)
        {
            order.TotalAmount -= line.LineTotal;

            if (order.TotalAmount < 0)
                order.TotalAmount = 0;

            OrderTotals.RefreshServiceCharge(order, order.TotalAmount);
        }

        var childLines = order.Lines.Where(x => x.ParentLineId == line.Id).ToList();
        foreach (var childLine in childLines)
        {
            await _recipeStockDeductionService.RestoreForOrderLineAsync(childLine, cancellationToken);
            _orderLineRepository.Delete(childLine);
            order.Lines.Remove(childLine);
        }

        await _recipeStockDeductionService.RestoreForOrderLineAsync(line, cancellationToken);

        _orderRepository.Update(order);
        _orderLineRepository.Delete(line);

        await _orderRepository.SaveChangesAsync(cancellationToken);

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
                    ActionType = "Delete",
                    OldValues = oldOrderLineValues,
                    NewValues = null,
                    Message = $"Sifariş sətri silindi. Sətir: {line.Id}, Sifariş: {line.OrderId}, Məhsul: {line.MenuItemId}, Məbləğ: {line.LineTotal}",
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
                    Message = $"Sifarişin cəmi yeniləndi. Sifariş: {order.Id}, Yeni ümumi məbləğ: {order.TotalAmount}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "DeleteOrderLine audit logları yazıldı. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
                line.Id,
                order.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "DeleteOrderLine audit log yazılarkən xəta baş verdi. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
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
            "OrderLine uğurla silindi. OrderLineId: {OrderLineId}, OrderId: {OrderId}",
            line.Id,
            order.Id);

        return new OrderResponse
        {
            Id = updatedOrder.Id,
            OrderNumber = updatedOrder.OrderNumber,
            RestaurantId = updatedOrder.RestaurantId,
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
                Note = x.Note,
                Status = x.Status.ToString(),
                ParentLineId = x.ParentLineId
            }).ToList()
        };
    }
}