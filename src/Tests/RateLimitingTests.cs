using System.Net;
using System.Reflection;
using System.Threading.RateLimiting;
using API.Controllers;
using API.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Xunit;

namespace Tests;

/// <summary>Endpoints that need no sign-in are capped per address, so codes and passwords cannot be tried at machine speed.</summary>
public class RateLimitingTests
{
    private static HttpContext From(string ip)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        return context;
    }

    private static int Allowed(string policy, int perMinute, string ip, int attempts)
    {
        var partition = RateLimitingExtensions.Partition(From(ip), policy, perMinute);
        using var limiter = partition.Factory(partition.PartitionKey);
        return Enumerable.Range(0, attempts).Count(_ => limiter.AttemptAcquire().IsAcquired);
    }

    [Fact]
    public void Only_the_allowed_number_of_calls_per_minute_gets_through()
    {
        Assert.Equal(10, Allowed(RateLimitingExtensions.Secret, 10, "10.0.0.1", 50));
    }

    [Fact]
    public void Every_address_has_its_own_allowance_and_its_own_window_per_policy()
    {
        var a = RateLimitingExtensions.Partition(From("10.0.0.1"), "login", 20);
        var b = RateLimitingExtensions.Partition(From("10.0.0.2"), "login", 20);
        var other = RateLimitingExtensions.Partition(From("10.0.0.1"), "secret", 10);

        Assert.NotEqual(a.PartitionKey, b.PartitionKey);
        Assert.NotEqual(a.PartitionKey, other.PartitionKey);
        Assert.Equal(a.PartitionKey, RateLimitingExtensions.Partition(From("10.0.0.1"), "login", 20).PartitionKey);
    }

    [Fact]
    public void Secret_codes_are_limited_harder_than_ordinary_sign_in_and_lookups()
    {
        var limits = RateLimitingExtensions.LimitsPerMinute;
        Assert.True(limits[RateLimitingExtensions.Secret] < limits[RateLimitingExtensions.Login]);
        Assert.True(limits[RateLimitingExtensions.Login] < limits[RateLimitingExtensions.Refresh]);
    }

    [Fact]
    public void Every_endpoint_open_without_sign_in_is_rate_limited()
    {
        // Provider webhooks are the one exception: Wolt/Bolt call from shared addresses and sign their bodies.
        var open = new List<string>();
        foreach (var controller in typeof(AuthController).Assembly.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract))
        {
            if (controller == typeof(DeliveryWebhooksController)) continue;
            var classAnonymous = controller.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
            var classLimited = controller.GetCustomAttribute<EnableRateLimitingAttribute>() is not null;

            foreach (var method in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.GetCustomAttributes().All(a => a is not Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute)) continue;
                var anonymous = classAnonymous || method.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
                var limited = classLimited || method.GetCustomAttribute<EnableRateLimitingAttribute>() is not null;
                if (anonymous && !limited) open.Add($"{controller.Name}.{method.Name}");
            }
        }

        Assert.Empty(open);
    }

    [Fact]
    public void Every_limit_named_on_an_endpoint_exists()
    {
        var names = typeof(AuthController).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<EnableRateLimitingAttribute>().Concat(t.GetMethods().SelectMany(m => m.GetCustomAttributes<EnableRateLimitingAttribute>())))
            .Select(a => a.PolicyName)
            .Distinct();

        Assert.All(names, n => Assert.Contains(n!, RateLimitingExtensions.LimitsPerMinute.Keys));
    }
}
