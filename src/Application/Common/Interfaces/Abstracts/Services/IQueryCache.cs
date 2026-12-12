namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>A shared short-lived store for query answers. It never throws: when the store is down, reads miss and writes are skipped.</summary>
public interface IQueryCache
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class;

    Task SetAsync<T>(string key, T value, TimeSpan duration, CancellationToken cancellationToken) where T : class;

    /// <summary>
    /// The current "version" of the given tags for a company; it changes whenever <see cref="InvalidateAsync"/> is called for any
    /// of them. Part of the key of an answer, so a changed tag makes the old answer unreachable. Null when the store is
    /// unavailable (the answer must then not be cached at all).
    /// </summary>
    Task<string?> GetVersionAsync(int companyId, IReadOnlyCollection<string> tags, CancellationToken cancellationToken);

    /// <summary>Marks the tags of a company as changed.</summary>
    Task InvalidateAsync(int companyId, IEnumerable<string> tags, CancellationToken cancellationToken);
}
