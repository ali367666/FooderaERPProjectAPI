using Application.Analytics.Dtos;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Analytics.Queries.SearchSalesReceipts;

public class SearchSalesReceiptsQueryHandler : IRequestHandler<SearchSalesReceiptsQuery, SalesReceiptsResponse>
{
    private readonly IAnalyticsRepository _analytics;
    private readonly ICurrentUserService _currentUser;

    public SearchSalesReceiptsQueryHandler(IAnalyticsRepository analytics, ICurrentUserService currentUser)
    {
        _analytics = analytics;
        _currentUser = currentUser;
    }

    public Task<SalesReceiptsResponse> Handle(SearchSalesReceiptsQuery request, CancellationToken cancellationToken)
    {
        var filter = request.Filter;
        if (filter.To <= filter.From)
            throw new BadRequestException("Bitmə tarixi başlanğıcdan sonra olmalıdır.");
        if (filter.MinAmount is { } min && filter.MaxAmount is { } max && max < min)
            throw new BadRequestException("Ən çox məbləğ ən azdan kiçik ola bilməz.");
        // each end is checked on its own — a start time alone outside the day must not slip through
        if ((filter.FromTime is { } from && (from < TimeSpan.Zero || from >= TimeSpan.FromDays(1)))
            || (filter.ToTime is { } to && (to < TimeSpan.Zero || to > TimeSpan.FromDays(1))))
            throw new BadRequestException("Saat 00:00 ilə 24:00 arasında olmalıdır.");

        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 200);
        return _analytics.SearchReceiptsAsync(_currentUser.CompanyId, filter, cancellationToken);
    }
}
