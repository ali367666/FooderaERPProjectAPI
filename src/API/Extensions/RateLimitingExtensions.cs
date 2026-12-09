using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Extensions;

/// <summary>
/// Caps how often one address may call the endpoints that need no sign-in (sign-in, token refresh, device
/// registration, licence import, public lookups), so codes and passwords cannot be tried at machine speed.
/// The limits are generous: a whole restaurant's terminals share one public address.
/// </summary>
public static class RateLimitingExtensions
{
    public const string Login = "login";
    public const string Refresh = "refresh";
    public const string Secret = "secret";
    public const string Public = "public";

    /// <summary>Name → how many calls per minute one address may make.</summary>
    public static readonly IReadOnlyDictionary<string, int> LimitsPerMinute = new Dictionary<string, int>
    {
        [Login] = 20,    // password / staff-code sign-in
        [Refresh] = 120, // many terminals renew tokens behind one address
        [Secret] = 10,   // one-time device codes and licence keys
        [Public] = 120,  // lookups, public menu, e-mail approval links
    };

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, token) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();

                await context.HttpContext.Response.WriteAsJsonAsync(
                    new { success = false, message = "Çox sayda sorğu göndərildi. Bir az gözləyib yenidən yoxlayın." }, token);
            };

            foreach (var (name, perMinute) in LimitsPerMinute)
                options.AddPolicy(name, context => Partition(context, name, perMinute));
        });

        return services;
    }

    public static RateLimitPartition<string> Partition(HttpContext context, string policy, int perMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{policy}:{context.Connection.RemoteIpAddress}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = perMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
}
