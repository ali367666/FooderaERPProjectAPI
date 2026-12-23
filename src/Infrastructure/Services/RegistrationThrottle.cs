using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

public sealed class RegistrationThrottle : AttemptLimit, IRegistrationThrottle
{
    public const int MaxAttempts = 3;

    public RegistrationThrottle(IMemoryCache cache, TimeProvider? clock = null) : base(cache, MaxAttempts, TimeSpan.FromHours(1), clock)
    {
    }
}
