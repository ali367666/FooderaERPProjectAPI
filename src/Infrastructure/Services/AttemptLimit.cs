using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Counted per address: every monitor of a restaurant has its own, and unlike a name the browser keeps it cannot be
/// changed by clearing the browser. Kept in memory, so restarting the server unlocks.
/// </summary>
public abstract class AttemptLimit : IAttemptLimit
{
    public static readonly TimeSpan Lock = TimeSpan.FromHours(1);

    private readonly IMemoryCache _cache;
    private readonly TimeProvider _clock;
    private readonly int _max;
    private readonly object _gate = new();

    protected AttemptLimit(IMemoryCache cache, int max, TimeProvider? clock)
    {
        _cache = cache;
        _max = max;
        _clock = clock ?? TimeProvider.System;
    }

    public TimeSpan? TryBegin(string? ipAddress)
    {
        lock (_gate)
        {
            if (Remaining(ipAddress) is { } locked)
                return locked;

            var attempts = Current(ipAddress) ?? new Attempts();
            attempts.Count++;
            attempts.Until = _clock.GetUtcNow() + Lock;
            _cache.Set(Key(ipAddress), attempts, Lock);
            return null;
        }
    }

    public TimeSpan? LockedFor(string? ipAddress)
    {
        lock (_gate)
            return Remaining(ipAddress);
    }

    public void Succeeded(string? ipAddress)
    {
        lock (_gate)
            _cache.Remove(Key(ipAddress));
    }

    private TimeSpan? Remaining(string? ipAddress) =>
        Current(ipAddress) is { } attempts && attempts.Count >= _max ? attempts.Until - _clock.GetUtcNow() : null;

    private Attempts? Current(string? ipAddress) =>
        _cache.TryGetValue(Key(ipAddress), out Attempts? attempts) && attempts is not null && _clock.GetUtcNow() < attempts.Until
            ? attempts
            : null;

    private object Key(string? ipAddress) => (GetType(), ipAddress ?? "");

    private sealed class Attempts
    {
        public int Count;
        public DateTimeOffset Until;
    }
}
