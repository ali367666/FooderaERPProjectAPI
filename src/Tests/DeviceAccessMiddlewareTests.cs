using System.Security.Claims;
using API.Middlewares;
using Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Xunit;

namespace Tests;

public class DeviceAccessMiddlewareTests
{
    private static async Task<bool> PassesOnUnregisteredDevice(string path)
    {
        var passed = false;
        var middleware = new DeviceAccessMiddleware(_ => { passed = true; return Task.CompletedTask; });

        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity("test")) };
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();

        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        var access = Substitute.For<IDeviceAccessService>();
        access.CheckAsync(1, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(AccessDecision.LicenseRequired);

        await middleware.InvokeAsync(context, user, access);
        return passed;
    }

    [Theory]
    [InlineData("/api/companies/lookup/001")]
    [InlineData("/api/company-settings/branding")]
    [InlineData("/api/auth/login")]
    public async Task What_the_sign_in_screen_needs_is_never_blocked(string path)
        => Assert.True(await PassesOnUnregisteredDevice(path));

    [Fact]
    public async Task Everything_else_is_blocked()
        => Assert.False(await PassesOnUnregisteredDevice("/api/orders"));
}
