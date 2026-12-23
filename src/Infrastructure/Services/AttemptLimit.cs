using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Counted per address: every monitor of a restaurant has its own, and unlike a name the browser keeps it cannot be
/// changed by clearing the browser. Kept in memory, so restarting the server unlocks.
/// </summary>
public abstract class AttemptLimit : IAttemptLimit
{
    /// <summary>How long a sign-in stays locked.</summary>
    public static readonly TimeSpan SignInLock = TimeSpan.FromMinutes(10);

    private readonly TimeSpan _lock;

    private readonly IMemoryCache _cache;
    private readonly TimeProvider _clock;
    private readonly int _max;
    private readonly object _gate = new();

    protected AttemptLimit(IMemoryCache cache, int max, TimeSpan lockFor, TimeProvider? clock)
    {
        _lock = lockFor;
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
            attempts.Until = _clock.GetUtcNow() + _lock;
            _cache.Set(Key(ipAddress), attempts, _lock);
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
