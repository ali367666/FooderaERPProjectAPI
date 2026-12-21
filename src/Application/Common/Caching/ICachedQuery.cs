namespace Application.Common.Caching;

/// <summary>
/// A read-only query whose answer may be reused. The answer is kept per company, so one company never sees another's.
/// <para>
/// Two ways to keep it fresh, which can be combined: it is reused only for <see cref="CacheDuration"/>, and it is dropped the
/// moment something it depends on is saved (<see cref="CacheTags"/>).
/// </para>
/// </summary>
public interface ICachedQuery
{
    /// <summary>Tells apart the answers of the same query: every parameter that changes the answer belongs here.</summary>
    string CacheKey { get; }

    /// <summary>The longest the answer may be reused, even if nothing it depends on changed (a safety net).</summary>
    TimeSpan CacheDuration { get; }

    /// <summary>
    /// The entity types (use <c>nameof(...)</c>) the answer is made from. Saving any row of one of them for the company drops the
    /// answer, so it is never older than the last change. Empty means only the duration limits its age.
    /// </summary>
    IReadOnlyCollection<string> CacheTags => Array.Empty<string>();

    /// <summary>
    /// The company the answer is about when the caller names one (only a SuperAdmin may look at another company; for everyone
    /// else the caller's own company is used whatever is named here). Null means the caller's company.
    /// </summary>
    int? CacheCompanyId => null;

    /// <summary>
    /// True when a SuperAdmin who names no company gets every company's data: that answer depends on all companies, so it is
    /// not kept. A company's own admin, and a SuperAdmin who names a company, are cached as usual.
    /// </summary>
    bool CacheOnlyWithCompany => false;
}
