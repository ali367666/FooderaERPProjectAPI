using Application.Analytics;
using Application.Common.Caching;
using Application.Common.Helpers;
using Application.Common.Interfaces.Abstracts.Services;
using Infrastructure.Persistence.Context;

namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>
/// Gives the facts of any period. A finished business day is read from the database once and kept (the facts of the past do not
/// change); the day still running, and the cut-off edges of the period, are always read fresh. Without a cache every day is read.
/// </summary>
internal sealed class SalesFactsProvider
{
    /// <summary>The tag a cached past day depends on; it is announced when something dated in the past is saved.</summary>
    public const string PastTag = "ReportsPast";

    /// <summary>A day counts as finished only this long after it ended, so a payment saved just after midnight is not missed.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(14);

    private readonly AppDbContext _context;
    private readonly IQueryCache? _cache;

    public SalesFactsProvider(AppDbContext context, IQueryCache? cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<SalesFacts> GetAsync(
        int companyId, int? restaurantId, DateTime from, DateTime to, TimeSpan dayStart, DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        if (to <= from)
            return new SalesFacts();

        var version = _cache is null
            ? null
            : await _cache.GetVersionAsync(companyId, new[] { PastTag, CacheTag.CompanyWide }, cancellationToken);

        var first = SalesReportMath.BusinessDay(from, dayStart);
        var last = SalesReportMath.BusinessDay(to.AddTicks(-1), dayStart);

        var byDay = new SortedDictionary<DateTime, SalesFacts>();

        bool Keepable(DateTime day)
        {
            var (start, end) = Bounds(day, dayStart);
            return version is not null && from <= start && end <= to && end <= nowUtc - Grace;
        }

        var days = new List<DateTime>();
        for (var day = first; day <= last; day = day.AddDays(1))
            days.Add(day);

        // The finished days are asked for all at once (the cache pipelines them).
        var keep = days.Where(Keepable).ToList();
        var hits = await Task.WhenAll(keep.Select(day =>
            _cache!.GetAsync<SalesFacts>(Key(companyId, restaurantId, day, dayStart, version!), cancellationToken)));
        for (var i = 0; i < keep.Count; i++)
            if (hits[i] is not null)
                byDay[keep[i]] = hits[i]!;

        var missing = days.Where(d => !byDay.ContainsKey(d)).ToList();

        // Days that have to be read: contiguous ones are read in a single go.
        var saves = new List<Task>();
        foreach (var run in Runs(missing))
        {
            var runFrom = Max(from, Bounds(run[0], dayStart).Start);
            var runTo = Min(to, Bounds(run[^1], dayStart).End);
            var loaded = await SalesFactsLoader.LoadByDayAsync(_context, companyId, restaurantId, runFrom, runTo, dayStart, cancellationToken);

            foreach (var day in run)
            {
                var facts = loaded.TryGetValue(day, out var found) ? found : new SalesFacts();
                byDay[day] = facts;

                if (Keepable(day))
                    saves.Add(_cache!.SetAsync(Key(companyId, restaurantId, day, dayStart, version!), facts, KeepFor, cancellationToken));
            }
        }

        await Task.WhenAll(saves);

        return SalesFacts.Merge(byDay.Values);
    }

    private static (DateTime Start, DateTime End) Bounds(DateTime day, TimeSpan dayStart)
    {
        // Baku has no daylight saving, so a business day is always 24 hours.
        var start = BusinessTime.ToUtc(day + dayStart);
        return (start, start.AddDays(1));
    }

    private static string Key(int companyId, int? restaurantId, DateTime day, TimeSpan dayStart, string version)
        => $"rpt:{companyId}:{restaurantId ?? 0}:{day:yyyyMMdd}:{(int)dayStart.TotalMinutes}:{version}";

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private static IEnumerable<List<DateTime>> Runs(List<DateTime> days)
    {
        List<DateTime>? run = null;
        foreach (var day in days)
        {
            if (run is not null && run[^1].AddDays(1) == day)
            {
                run.Add(day);
                continue;
            }

            if (run is not null)
                yield return run;
            run = new List<DateTime> { day };
        }

        if (run is not null)
            yield return run;
    }
}
