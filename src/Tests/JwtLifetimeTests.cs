using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace Tests;

public class JwtLifetimeTests
{
    private static async Task<(double AccessMinutes, double RefreshMinutes)> Lifetimes(params (string Key, string Value)[] settings)
    {
        var values = settings.ToDictionary(x => x.Key, x => (string?)x.Value);
        values["Jwt:Secret"] = new string('k', 64);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var service = new JwtTokenService(configuration, Substitute.For<IRefreshTokenRepository>(), db);

        var start = DateTime.UtcNow;
        var login = await service.CreateTokenAsync(new User { Id = 1, CompanyId = 1, UserName = "u" }, []);

        return ((login.AccessTokenExpiration - start).TotalMinutes, (login.RefreshTokenExpiration - start).TotalMinutes);
    }

    [Fact]
    public async Task Lifetimes_come_from_the_settings()
    {
        var (access, refresh) = await Lifetimes(("Jwt:ExpirationMinutes", "30"), ("Jwt:RefreshExpirationMinutes", "1440"));

        Assert.InRange(access, 29, 31);
        Assert.InRange(refresh, 1439, 1441);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("abc")]
    public async Task Missing_or_unusable_settings_keep_a_quarter_hour_and_a_week(string? value)
    {
        var (access, refresh) = value is null
            ? await Lifetimes()
            : await Lifetimes(("Jwt:ExpirationMinutes", value), ("Jwt:RefreshExpirationMinutes", value));

        Assert.InRange(access, 14, 16);
        Assert.InRange(refresh, 10079, 10081);
    }
}
