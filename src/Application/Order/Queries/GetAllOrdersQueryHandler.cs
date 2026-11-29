using Application.Order.Queries.GetAllOrders;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Queries.GetAll;

public class GetAllOrdersQueryHandler : IRequestHandler<GetAllOrdersQuery, List<OrderResponse>>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ICompanySettingsRepository _settingsRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetAllOrdersQueryHandler(
        IOrderRepository orderRepository,
        ICompanySettingsRepository settingsRepository,
        ICurrentUserService currentUserService)
    {
        _settingsRepository = settingsRepository;
        _orderRepository = orderRepository;
        _currentUserService = currentUserService;
    }

    public async Task<List<OrderResponse>> Handle(GetAllOrdersQuery request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        var filter = request.Filter;
        if (filter is not null && (filter.Period is not null || filter.From is not null || filter.To is not null || filter.FromTime is not null || filter.ToTime is not null))
        {
            var settings = await _settingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);
            var window = Application.Reports.ReportPeriodResolver.Resolve(
                new Application.Reports.Dtos.BusinessReportRequest
                {
                    Period = filter.Period ?? ReportPeriod.Custom,
                    From = filter.From ?? filter.To,
                    To = filter.To ?? filter.From,
                },
                BusinessTime.Now,
                Application.Reports.ReportPeriodResolver.DayStartFor(settings));
            window = Application.Reports.ReportPeriodResolver.WithTimes(window, filter.FromTime, filter.ToTime, filter.From, filter.To);
            filter = filter with { PaidFromUtc = window.FromUtc, PaidToUtc = window.ToUtc };
        }

        var orders = await _orderRepository.GetAllAsync(companyId, filter, cancellationToken);
        var hasLegacyLineTotals = false;

        foreach (var order in orders)
        {
            foreach (var line in order.Lines)
            {
                var expectedLineTotal = OrderLinePricing.ComputeLineTotal(line);
                if (line.LineTotal != expectedLineTotal)
                {
                    line.LineTotal = expectedLineTotal;
                    hasLegacyLineTotals = true;
                }
            }

            var subtotal = order.Lines
                .DistinctBy(x => x.Id)
                .Where(x => x.Status != OrderLineStatus.Cancelled)
                .Sum(x => x.LineTotal);
            var expectedOrderTotal = order.IsPaid ? order.TotalAmount : Math.Max(0, subtotal - order.DiscountAmount);

            if (!order.IsPaid && order.TotalAmount != expectedOrderTotal)
            {
                order.TotalAmount = expectedOrderTotal;
                hasLegacyLineTotals = true;
            }
        }

        if (hasLegacyLineTotals)
            await _orderRepository.SaveChangesAsync(cancellationToken);

        return orders.Select(order => new OrderResponse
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
            IsPaid = order.IsPaid,
            PaidAt = order.PaidAt,
            PaymentMethod = order.PaymentMethod?.ToString(),
            PaidAmount = order.PaidAmount,
            ChangeAmount = order.ChangeAmount,
            ReceiptNumber = order.ReceiptNumber,
            TableHourlyRate = order.Table?.HourlyRate,
            TableRentalStartedAt = order.TableRentalStartedAt,
            TableRentalStoppedAt = order.TableRentalStoppedAt,
            TableRentalAmount = order.TableRentalAmount,
            HoldUntilUtc = order.HoldUntilUtc,
            BillPrintedAt = order.BillPrintedAt,
            IsBillLocked = order.IsBillLocked,
            IsDelivery = order.IsDelivery,
            IsBanquet = order.IsBanquet,
            BanquetTables = order.BanquetTables
                .Select(b => new Application.Banquets.Dtos.BanquetTableRef
                {
                    Id = b.TableId,
                    Name = b.Table?.Name ?? string.Empty,
                    Capacity = b.Table?.Capacity ?? 0,
                    SectionId = b.Table?.SectionId
                })
                .ToList(),
            DeliveryAddress = order.DeliveryAddress,
            DeliveryPhone = order.DeliveryPhone,
            DeliveryDriverEmployeeId = order.DeliveryDriverEmployeeId,
            DeliveryDriverName = order.DeliveryDriverEmployee != null ? $"{order.DeliveryDriverEmployee.FirstName} {order.DeliveryDriverEmployee.LastName}" : null,
            Lines = order.Lines.DistinctBy(x => x.Id).Select(x => new OrderLineResponse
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
                CreatedAtUtc = x.CreatedAtUtc,
                DiscountAmount = x.DiscountAmount,
                PreparationType = x.PreparationType,
                Note = x.Note,
                Status = x.Status.ToString()
            }).ToList()
        }).ToList();
    }
}