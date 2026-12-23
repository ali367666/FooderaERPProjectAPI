using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Five wrong attempts with no right one between them close the sign-in of that terminal for ten minutes. A terminal names itself, so unknown names
/// also share a much higher limit for the address they come from. A terminal that has signed in before is known and left out of that shared
/// limit: a stranger's guesses never close a working terminal, even when a proxy makes everyone appear to come from one address.
/// </summary>
public sealed class PosLoginThrottle : IPosLoginThrottle
{
    public const int MaxPerTerminal = 5;
    public const int MaxPerAddress = 15;
    public static readonly TimeSpan Window = AttemptLimit.SignInLock;

    private const int MaxTerminalLength = 64;

    private readonly IMemoryCache _cache;
    private readonly TimeProvider _clock;
    private readonly object _gate = new();

    public PosLoginThrottle(IMemoryCache cache, TimeProvider? clock = null)
    {
        _cache = cache;
        _clock = clock ?? TimeProvider.System;
    }

    public bool TryBegin(int companyId, string? ipAddress, string? terminal, bool known)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();

            // The address comes first: once it is full, new terminal names are not even remembered.
            var address = known ? null : Current(AddressKey(companyId, ipAddress), now);
            if (address is { Count: >= MaxPerAddress })
                return false;

            var own = Current(TerminalKey(companyId, ipAddress, terminal), now);
            if (own.Count >= MaxPerTerminal)
                return false;

            if (address is not null)
                Count(address, MaxPerAddress, now);
            Count(own, MaxPerTerminal, now);
            return true;
        }
    }

    public void Succeeded(int companyId, string? ipAddress, string? terminal, bool known)
    {
        lock (_gate)
        {
            // A known terminal's attempt was never counted for the address.
            if (!known)
                Uncount(AddressKey(companyId, ipAddress));
            _cache.Remove(TerminalKey(companyId, ipAddress, terminal));
        }
    }

    public TimeSpan? LockedFor(int companyId, string? ipAddress, string? terminal, bool known)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            var own = Current(TerminalKey(companyId, ipAddress, terminal), now);
            if (own.Count >= MaxPerTerminal)
                return own.Until - now;

            var address = known ? null : Current(AddressKey(companyId, ipAddress), now);
            return address is { Count: >= MaxPerAddress } ? address.Until - now : null;
        }
    }

    private Attempts Current(object key, DateTimeOffset now)
    {
        if (_cache.TryGetValue(key, out Attempts? attempts) && attempts is not null && now < attempts.Until)
            return attempts;

        attempts = new Attempts { Until = now + Window };
        // Only clears old entries away; whether an entry still counts is decided by Until.
        _cache.Set(key, attempts, Window * 2);
        return attempts;
    }

    private static void Count(Attempts attempts, int limit, DateTimeOffset now)
    {
        if (++attempts.Count == limit)
            attempts.Until = now + Window;
    }

    private void Uncount(object key)
    {
        if (_cache.TryGetValue(key, out Attempts? attempts) && attempts is { Count: > 0 })
            attempts.Count--;
    }

    private static object AddressKey(int companyId, string? ipAddress) => (nameof(PosLoginThrottle), companyId, ipAddress ?? "");

    /// <summary>A named terminal keeps its count wherever it connects from; an unnamed one is told apart only by its address.</summary>
    private static object TerminalKey(int companyId, string? ipAddress, string? terminal) =>
        string.IsNullOrWhiteSpace(terminal)
            ? (nameof(PosLoginThrottle), companyId, ipAddress ?? "", "")
            : (nameof(PosLoginThrottle), companyId, "", Short(terminal));

    private static string Short(string terminal) => terminal.Length > MaxTerminalLength ? terminal[..MaxTerminalLength] : terminal;

    private sealed class Attempts
    {
        public int Count;
        public DateTimeOffset Until;
    }
}
