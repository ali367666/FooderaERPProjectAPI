using Application.Analytics.Dtos;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.Analytics.Queries;

public class GetSalesReportQueryHandler : IRequestHandler<GetSalesReportQuery, SalesReportResponse>
{
    private readonly IAnalyticsRepository _analyticsRepository;
    private readonly ICurrentUserService _currentUserService;

    private readonly ICompanySettingsRepository _settingsRepository;

    public GetSalesReportQueryHandler(
        IAnalyticsRepository analyticsRepository, ICompanySettingsRepository settingsRepository, ICurrentUserService currentUserService)
    {
        _settingsRepository = settingsRepository;
        _analyticsRepository = analyticsRepository;
        _currentUserService = currentUserService;
    }

    public async Task<SalesReportResponse> Handle(GetSalesReportQuery request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dayStart = ReportPeriodResolver.DayStartFor(await _settingsRepository.GetByCompanyIdAsync(companyId, cancellationToken));
        var report = await _analyticsRepository.GetSalesReportWithInsightsAsync(companyId, request.From, request.To, request.RestaurantId, dayStart, cancellationToken);

        // The totals above are made from the receipts; the receipts themselves (thousands for a long period, listed twice) are not
        // sent. The "Satış çekləri" report pages through them, and a table's sittings are fetched when its row is opened,
        // both through the receipts search.
        report.Receipts = new();
        foreach (var table in report.Tables)
            table.Sessions = new();
        return report;
    }
}
