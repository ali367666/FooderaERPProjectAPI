using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Orders.Services;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Commands.Submit;

public class SubmitOrderCommandHandler : IRequestHandler<SubmitOrderCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IMenuItemSetComponentRepository _setComponentRepository;
    private readonly ICurrentUserService _currentUserService;

    public SubmitOrderCommandHandler(
        IOrderRepository orderRepository,
        IMenuItemSetComponentRepository setComponentRepository,
        ICurrentUserService currentUserService)
    {
        _setComponentRepository = setComponentRepository;
        _orderRepository = orderRepository;
        _currentUserService = currentUserService;
    }

    public async Task<OrderResponse> Handle(SubmitOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        var order = await _orderRepository.GetByIdAsync(request.OrderId, companyId, cancellationToken);
        if (order is null)
            throw new NotFoundException("Sifariş tapılmadı.");

        // OK on a table that is already open confirms what was added since.
        if (order.Status is OrderStatus.Paid or OrderStatus.Cancelled)
            throw new BadRequestException("Ödənilmiş və ya ləğv edilmiş sifarişi təsdiqləmək olmaz.");

        if (order.Lines.Count == 0)
            throw new BadRequestException("Göndərməzdən əvvəl sifarişə ən azı bir məhsul əlavə edin.");

        // A set may cap how many products the waiter picks from a category (e.g. 1 of its 3 desserts).
        foreach (var setLine in order.Lines.DistinctBy(x => x.Id)
                     .Where(x => x.ParentLineId == null && x.MenuItem.IsSet && x.Status != OrderLineStatus.Cancelled))
        {
            var components = await _setComponentRepository.GetBySetMenuItemIdAsync(setLine.MenuItemId, cancellationToken);
            if (SetSelectionRules.FindCapViolation(setLine, order.Lines, components) is { } violation)
                throw new BadRequestException(violation);
        }

        if (order.Status == OrderStatus.Draft)
            order.Status = OrderStatus.Open;
        var now = DateTime.UtcNow;
        foreach (var line in order.Lines.Where(x => x.ConfirmedAt is null && x.Status != OrderLineStatus.Cancelled))
            line.ConfirmedAt = now;
        _orderRepository.Update(order);
        await _orderRepository.SaveChangesAsync(cancellationToken);

        var updatedOrder = await _orderRepository.GetByIdAsync(order.Id, companyId, cancellationToken);
        if (updatedOrder is null)
            throw new NotFoundException("Yenilənmiş sifariş tapılmadı.");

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
            ProcessedByUserId = updatedOrder.ProcessedByUserId,
            ProcessedByUserName = updatedOrder.ProcessedByUser?.FullName,
            ProcessedAt = updatedOrder.ProcessedAt,
            Status = updatedOrder.Status.ToString(),
            Note = updatedOrder.Note,
            GuestCount = updatedOrder.GuestCount,
            CounterpartyId = updatedOrder.CounterpartyId,
            CounterpartyName = updatedOrder.Counterparty?.Name,
            CounterpartyDebtAmount = updatedOrder.Counterparty?.CurrentDebtAmount,
            OpenedAt = updatedOrder.OpenedAt,
            ClosedAt = updatedOrder.ClosedAt,
            TotalAmount = Math.Max(0, updatedOrder.Lines
                .DistinctBy(x => x.Id)
                .Where(x => x.Status != OrderLineStatus.Cancelled)
                .Sum(x => x.UnitPrice * x.Quantity) - updatedOrder.DiscountAmount),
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
                Status = x.Status.ToString()
            }).ToList()
        };
    }
}
