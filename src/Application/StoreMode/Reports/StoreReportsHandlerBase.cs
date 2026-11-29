using Application.Reports;

namespace Application.StoreMode.Reports;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreReportsHandlerBase
{
    protected static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    protected static (DateTime FromUtc, DateTime ToUtc) Bounds(DateTime from, DateTime to)
        => (ReportPeriodResolver.StoreFromUtc(from), ReportPeriodResolver.StoreToUtc(to));
}
