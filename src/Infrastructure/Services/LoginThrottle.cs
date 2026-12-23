using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

public sealed class LoginThrottle : AttemptLimit, ILoginThrottle
{
    public const int MaxAttempts = 5;

    public LoginThrottle(IMemoryCache cache, TimeProvider? clock = null) : base(cache, MaxAttempts, SignInLock, clock)
    {
    }
}
