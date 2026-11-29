using Application.Order.Dtos.Request;
using Application.Order.Models;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Reports;
using Application.Reports.Dtos;
using Domain.Enums;

namespace Application.Order;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class SalesDocumentsHandlerBase
{
    protected readonly ICompanySettingsRepository _settings;
    protected readonly ICurrentUserService _currentUser;

    protected SalesDocumentsHandlerBase(ICompanySettingsRepository settings, ICurrentUserService currentUser)
    {
        _settings = settings;
        _currentUser = currentUser;
    }

    protected async Task<SalesDocumentFilter> BuildFilterAsync(SalesDocumentsRequest request, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dayStart = ReportPeriodResolver.DayStartFor(await _settings.GetByCompanyIdAsync(companyId, ct));
        DateTime? fromUtc = null, toUtc = null;

        if (request.From is not null || request.To is not null)
        {
            // Only an end date = everything up to that day.
            var window = ReportPeriodResolver.Resolve(
                new BusinessReportRequest { Period = ReportPeriod.Custom, From = request.From ?? request.To, To = request.To },
                BusinessTime.Now, dayStart);
            window = ReportPeriodResolver.WithTimes(window, request.FromTime, request.ToTime, request.From, request.To);
            fromUtc = request.From is null ? null : window.FromUtc;
            toUtc = window.ToUtc;
        }

        var status = string.Equals(request.Status, SalesDocumentStatus.Paid, StringComparison.OrdinalIgnoreCase) ? SalesDocumentStatus.Paid
            : string.Equals(request.Status, SalesDocumentStatus.Cancelled, StringComparison.OrdinalIgnoreCase) ? SalesDocumentStatus.Cancelled
            : null;

        return new SalesDocumentFilter(
            companyId, fromUtc, toUtc, status,
            string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim(),
            request.RestaurantId is > 0 ? request.RestaurantId : null);
    }
}
