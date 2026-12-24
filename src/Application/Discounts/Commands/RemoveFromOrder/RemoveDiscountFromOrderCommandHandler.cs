using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Discounts.Commands.RemoveFromOrder;

public class RemoveDiscountFromOrderCommandHandler : IRequestHandler<RemoveDiscountFromOrderCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IDiscountRepository _discountRepository;
    private readonly ICurrentUserService _currentUser;

    public RemoveDiscountFromOrderCommandHandler(
        IOrderRepository orderRepository,
        IDiscountRepository discountRepository,
        ICurrentUserService currentUser)
    {
        _orderRepository = orderRepository;
        _discountRepository = discountRepository;
        _currentUser = currentUser;
    }

    public async Task<OrderResponse> Handle(RemoveDiscountFromOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUser.CompanyId;

        var order = await _orderRepository.GetByIdWithLinesAsync(request.OrderId, companyId, cancellationToken)
            ?? throw new NotFoundException("Sifariş tapılmadı.");

        OrderGuards.EnsureNotBillLocked(order);

        if (order.IsPaid)
            throw new BadRequestException("Ödənilmiş sifarişdən endirim silinə bilməz.");

        if (order.DiscountId.HasValue)
        {
            var discount = await _discountRepository.GetByIdAsync(order.DiscountId.Value, companyId, cancellationToken);
            if (discount is not null && discount.UsedCount > 0)
            {
                discount.UsedCount--;
                _discountRepository.Update(discount);
            }
        }

        order.DiscountId = null;
        order.DiscountCode = null;
        order.DiscountAmount = 0;
        OrderTotals.Apply(order, order.Lines
            .Where(x => x.Status != OrderLineStatus.Cancelled)
            .Sum(x => x.LineTotal));

        _orderRepository.Update(order);
        await _discountRepository.SaveChangesAsync(cancellationToken);

        return new OrderResponse
        {
            Id = order.Id,
            CompanyId = order.CompanyId,
            OrderNumber = order.OrderNumber,
            RestaurantId = order.RestaurantId,
            RestaurantName = order.Restaurant?.Name,
            TableId = order.TableId,
            TableName = order.Table?.Name,
            WaiterId = order.WaiterId,
            WaiterName = order.Waiter != null ? $"{order.Waiter.FirstName} {order.Waiter.LastName}" : null,
            ProcessedByUserId = order.ProcessedByUserId,
            ProcessedByUserName = order.ProcessedByUser?.FullName,
            ProcessedAt = order.ProcessedAt,
            Status = order.Status.ToString(),
            Note = order.Note,
            GuestCount = order.GuestCount,
            CounterpartyId = order.CounterpartyId,
            CounterpartyName = order.Counterparty?.Name,
            CounterpartyDebtAmount = order.Counterparty?.CurrentDebtAmount,
            OpenedAt = order.OpenedAt,
            ClosedAt = order.ClosedAt,
            TotalAmount = order.TotalAmount,
            DiscountCode = order.DiscountCode,
            DiscountAmount = order.DiscountAmount,
            ServiceChargeAmount = order.ServiceChargeAmount,
            ServiceChargePercent = order.ServiceChargePercent,
            IsPaid = order.IsPaid,
            PaidAt = order.PaidAt,
            PaymentMethod = order.PaymentMethod?.ToString(),
            PaidAmount = order.PaidAmount,
            ChangeAmount = order.ChangeAmount,
            ReceiptNumber = order.ReceiptNumber,
            TableHourlyRate = order.Table?.HourlyRate,
            TableRentalStartedAt = order.TableRentalStartedAt,
            TableRentalStoppedAt = order.TableRentalStoppedAt,
            TableRentalPausedAt = order.TableRentalPausedAt,
            TableRentalAmount = order.TableRentalAmount,
            HoldUntilUtc = order.HoldUntilUtc,
            BillPrintedAt = order.BillPrintedAt,
            IsBillLocked = order.IsBillLocked,
            IsDelivery = order.IsDelivery,
            IsBanquet = order.IsBanquet,
            DeliveryAddress = order.DeliveryAddress,
            DeliveryPhone = order.DeliveryPhone,
            DeliveryDriverEmployeeId = order.DeliveryDriverEmployeeId,
            DeliveryDriverName = order.DeliveryDriverEmployee != null ? $"{order.DeliveryDriverEmployee.FirstName} {order.DeliveryDriverEmployee.LastName}" : null,
            Lines = order.Lines.Select(x => new OrderLineResponse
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
                Status = x.Status.ToString(),
                Note = x.Note,
            }).ToList(),
        };
    }
}
