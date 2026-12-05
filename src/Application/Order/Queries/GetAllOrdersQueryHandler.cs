using Application.Order.Queries.GetAllOrders;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Orders.Dtos;
using Application.Orders.Mapping;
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
        if (OrderTotalsRepair.Apply(orders))
            await _orderRepository.SaveChangesAsync(cancellationToken);

        return orders.Select(OrderResponseMapper.ToResponse).ToList();
    }
}
