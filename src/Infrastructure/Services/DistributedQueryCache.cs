using System.Text.Json;
using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

/// <summary>
/// Keeps query answers in the shared cache (Redis; plain memory when no Redis is configured). A cache is only a speed-up:
/// any failure is logged and treated as a miss, so the system keeps working when Redis is down.
/// </summary>
public sealed class DistributedQueryCache : IQueryCache
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // After a failure the cache is left alone for a while, so a stopped Redis costs one slow request instead of every request.
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(30);
    private static long _pausedUntilTicks;

    private readonly IDistributedCache _cache;
    private readonly ILogger<DistributedQueryCache> _logger;

    public DistributedQueryCache(IDistributedCache cache, ILogger<DistributedQueryCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    private static bool Paused => DateTime.UtcNow.Ticks < Interlocked.Read(ref _pausedUntilTicks);

    private static void Pause() => Interlocked.Exchange(ref _pausedUntilTicks, DateTime.UtcNow.Add(PauseAfterFailure).Ticks);

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken) where T : class
    {
        if (Paused)
            return null;

        try
        {
            var bytes = await _cache.GetAsync(key, cancellationToken);
            return bytes is null ? null : JsonSerializer.Deserialize<T>(bytes, Json);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Pause();
            _logger.LogWarning(ex, "Cache read failed for {Key}; going to the database and leaving the cache alone for a while", key);
            return null;
        }
    }

    public async Task<string?> GetVersionAsync(int companyId, IReadOnlyCollection<string> tags, CancellationToken cancellationToken)
    {
        if (Paused)
            return null;

        try
        {
            var parts = await Task.WhenAll(tags.Select(tag => VersionOfAsync(companyId, tag, cancellationToken)));
            return string.Join('.', parts);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Pause();
            _logger.LogWarning(ex, "Cache version read failed; going to the database and leaving the cache alone for a while");
            return null;
        }
    }

    public async Task InvalidateAsync(int companyId, IEnumerable<string> tags, CancellationToken cancellationToken)
    {
        if (Paused)
            return;

        try
        {
            var now = NewVersion();
            await Task.WhenAll(tags.Select(tag => _cache.SetStringAsync(VersionKey(companyId, tag), now, cancellationToken)));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A change we could not announce: answers may now be stale until their duration ends. Say so loudly.
            Pause();
            _logger.LogError(ex, "Cache invalidation failed for company {CompanyId}; cached answers may stay old until they expire", companyId);
        }
    }

    // A version is a moment in time, never a counter: if the store loses the key (eviction, restart) the next one is still
    // different from every version an old answer was saved under.
    private static string NewVersion() => DateTime.UtcNow.Ticks.ToString("x") + Interlocked.Increment(ref _sequence).ToString("x");
    private static long _sequence;

    private static string VersionKey(int companyId, string tag) => $"ver:{companyId}:{tag}";

    private async Task<string> VersionOfAsync(int companyId, string tag, CancellationToken cancellationToken)
    {
        var key = VersionKey(companyId, tag);
        var current = await _cache.GetStringAsync(key, cancellationToken);
        if (current is not null)
            return current;

        var created = NewVersion();
        await _cache.SetStringAsync(key, created, cancellationToken);
        return created;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan duration, CancellationToken cancellationToken) where T : class
    {
        if (Paused)
            return;

        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
            await _cache.SetAsync(key, bytes, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = duration }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Pause();
            _logger.LogWarning(ex, "Cache write failed for {Key}", key);
        }
    }
}
