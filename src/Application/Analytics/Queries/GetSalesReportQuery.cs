using Application.Analytics.Dtos;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Analytics.Queries;

/// <param name="RestaurantId">One branch of the company; all of them when empty.</param>
public record GetSalesReportQuery(DateTime From, DateTime To, int? RestaurantId = null) : IRequest<SalesReportResponse>, Application.Common.Caching.ICachedQuery
{
    // The report of a long period is heavy and the same for everyone who asks for it; a few seconds of delay do not matter.
    // "To" is usually "now", which differs by milliseconds from one request to the next; the minute is what tells reports apart.
    public string CacheKey => $"{Minute(From)}:{Minute(To)}:{RestaurantId}";

    private static long Minute(DateTime value) => value.Ticks / TimeSpan.TicksPerMinute;

    public TimeSpan CacheDuration => TimeSpan.FromSeconds(20);

    /// <summary>A change to something already reported on a finished day shows at once; today's own sales show within the duration.</summary>
    public IReadOnlyCollection<string> CacheTags => new[] { "ReportsPast" };
}
