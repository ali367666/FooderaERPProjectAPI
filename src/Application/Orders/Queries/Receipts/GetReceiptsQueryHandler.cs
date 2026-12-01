using Application.Orders.Dtos.Response;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.Reports.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Queries.Receipts;

public class GetReceiptsQueryHandler : IRequestHandler<GetReceiptsQuery, ReceiptListResponse>
{
    private readonly IOrderRepository _orders;
    private readonly ICompanySettingsRepository _settings;
    private readonly ICurrentUserService _currentUser;

    public GetReceiptsQueryHandler(IOrderRepository orders, ICompanySettingsRepository settings, ICurrentUserService currentUser)
    {
        _orders = orders;
        _settings = settings;
        _currentUser = currentUser;
    }

    public async Task<ReceiptListResponse> Handle(GetReceiptsQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var settings = await _settings.GetByCompanyIdAsync(companyId, ct);
        // No period and no date: today.
        var period = query.Period ?? (query.From is null && query.To is null ? ReportPeriod.Today : ReportPeriod.Custom);
        var window = ReportPeriodResolver.Resolve(
            new BusinessReportRequest { Period = period, From = query.From ?? query.To, To = query.To ?? query.From },
            BusinessTime.Now,
            ReportPeriodResolver.DayStartFor(settings));
        window = ReportPeriodResolver.WithTimes(window, query.FromTime, query.ToTime, query.From, query.To);

        var items = await _orders.GetReceiptsAsync(companyId, query.RestaurantId, window.FromUtc, window.ToUtc, ct);
        return new ReceiptListResponse
        {
            FromDate = (window.FromLocal).Date,
            ToDate = (window.ToLocal.AddTicks(-1)).Date,
            FromDateTime = window.FromLocal,
            ToDateTime = window.ToLocal,
            Count = items.Count,
            Total = items.Sum(i => i.TotalAmount),
            Items = items,
        };
    }
}
