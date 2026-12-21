using Application.Common.Helpers;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Company.Commands.SetArchived;
using Application.License;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using Xunit;

namespace Tests;

public class CompanyLicenseRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_base_subscription_without_a_date_is_not_metered()
    {
        Assert.False(new CompanyLicense().IsBaseExpired(Now));
    }

    [Fact]
    public void A_cloud_base_subscription_expires_at_its_date()
    {
        var license = new CompanyLicense { BaseExpiresAtUtc = Now.AddMinutes(-1) };
        Assert.True(license.IsBaseExpired(Now));
        license.BaseExpiresAtUtc = Now.AddDays(1);
        Assert.False(license.IsBaseExpired(Now));
    }

    [Fact]
    public void A_local_installation_is_never_blocked_by_the_base_subscription()
    {
        var license = new CompanyLicense { DeploymentType = DeploymentType.Local, BaseExpiresAtUtc = Now.AddDays(-30) };
        Assert.False(license.IsBaseExpired(Now));
    }

    [Fact]
    public void Remote_access_needs_both_the_switch_and_an_unexpired_date()
    {
        Assert.False(new CompanyLicense { RemoteAccessEnabled = true }.IsRemoteAccessActive(Now));
        Assert.False(new CompanyLicense { RemoteAccessExpiresAtUtc = Now.AddDays(5) }.IsRemoteAccessActive(Now));
        Assert.False(new CompanyLicense { RemoteAccessEnabled = true, RemoteAccessExpiresAtUtc = Now.AddDays(-1) }.IsRemoteAccessActive(Now));
        Assert.True(new CompanyLicense { RemoteAccessEnabled = true, RemoteAccessExpiresAtUtc = Now.AddDays(5) }.IsRemoteAccessActive(Now));
    }
}

public class ExtendLicenseTests
{
    private static (ExtendCompanyLicenseCommandHandler Handler, CompanyLicense License, ILicenseRepository Repo, IDeviceAccessService Access) Build(bool superAdmin = true)
    {
        var license = new CompanyLicense { CompanyId = 1 };
        var repo = Substitute.For<ILicenseRepository>();
        repo.GetOrCreateAsync(1, Arg.Any<CancellationToken>()).Returns(license);
        repo.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(license);
        repo.GetPaymentsAsync(1, Arg.Any<CancellationToken>()).Returns(new List<LicensePayment>());
        repo.GetDevicesAsync(1, Arg.Any<CancellationToken>()).Returns(new List<TrustedDevice>());
        var user = Substitute.For<ICurrentUserService>();
        user.IsSuperAdmin.Returns(superAdmin);
        var access = Substitute.For<IDeviceAccessService>();
        return (new ExtendCompanyLicenseCommandHandler(repo, user, access), license, repo, access);
    }

    private static ExtendCompanyLicenseCommand Cmd(string kind, int months = 1, decimal amount = 10) =>
        new(1, new ExtendLicenseRequest { Kind = kind, Months = months, Amount = amount });

    [Fact]
    public async Task Only_the_platform_admin_may_extend()
    {
        var (handler, _, _, _) = Build(superAdmin: false);
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd("Base"), default));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    public async Task The_number_of_months_must_be_between_one_and_thirty_six(int months)
    {
        var (handler, _, _, _) = Build();
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd("Base", months), default));
    }

    [Fact]
    public async Task A_negative_amount_is_refused()
    {
        var (handler, _, _, _) = Build();
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd("Base", 1, -1), default));
    }

    [Fact]
    public async Task A_base_payment_starts_today_and_ends_the_same_day_next_month()
    {
        var (handler, license, _, _) = Build();
        var before = DateTime.UtcNow;

        await handler.Handle(Cmd("Base", 1), default);

        Assert.NotNull(license.BaseExpiresAtUtc);
        Assert.InRange(license.BaseExpiresAtUtc!.Value, before.AddMonths(1), DateTime.UtcNow.AddMonths(1));
        Assert.Null(license.RemoteAccessExpiresAtUtc);
        Assert.False(license.RemoteAccessEnabled);
    }

    [Fact]
    public async Task Paying_early_extends_from_the_current_end_date()
    {
        var (handler, license, _, _) = Build();
        var current = DateTime.UtcNow.AddDays(10);
        license.BaseExpiresAtUtc = current;

        await handler.Handle(Cmd("Base", 3), default);

        Assert.Equal(current.AddMonths(3), license.BaseExpiresAtUtc);
    }

    [Fact]
    public async Task Paying_after_expiry_counts_from_today_not_from_the_old_date()
    {
        var (handler, license, _, _) = Build();
        license.BaseExpiresAtUtc = DateTime.UtcNow.AddDays(-40);
        var before = DateTime.UtcNow;

        await handler.Handle(Cmd("Base", 1), default);

        Assert.True(license.BaseExpiresAtUtc > before.AddDays(25));
    }

    [Fact]
    public async Task An_online_payment_switches_remote_access_on_and_leaves_the_base_date_alone()
    {
        var (handler, license, _, _) = Build();
        var baseDate = DateTime.UtcNow.AddDays(5);
        license.BaseExpiresAtUtc = baseDate;

        await handler.Handle(Cmd("Online", 2), default);

        Assert.True(license.RemoteAccessEnabled);
        Assert.NotNull(license.RemoteAccessExpiresAtUtc);
        Assert.Equal(baseDate, license.BaseExpiresAtUtc);
    }

    [Fact]
    public async Task The_payment_is_recorded_with_its_kind_and_the_reminder_counter_restarts()
    {
        var (handler, license, repo, access) = Build();
        license.LastBaseNoticeDays = 1;

        await handler.Handle(Cmd("Base", 1, 25m), default);

        Assert.Null(license.LastBaseNoticeDays);
        await repo.Received(1).AddPaymentAsync(
            Arg.Is<LicensePayment>(p => p.Kind == LicensePaymentKind.Base && p.Amount == 25m && p.Months == 1), Arg.Any<CancellationToken>());
        access.Received(1).Invalidate(1);
    }
}

public class DeviceAccessTests
{
    private static (DeviceAccessService Service, AppDbContext Db) Build(bool local = false)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var deployment = Substitute.For<IDeploymentInfo>();
        deployment.IsLocal.Returns(local);
        return (new DeviceAccessService(db, new MemoryCache(new MemoryCacheOptions()), deployment, new DateLicenseKeyCheck()), db);
    }

    private static async Task Seed(AppDbContext db, int id, bool archived = false, CompanyLicense? license = null)
    {
        db.Companies.Add(new Company { Id = id, Name = "C" + id, CompanyCode = "C" + id, CountryCode = "AZ", IsArchived = archived });
        if (license is not null)
        {
            license.CompanyId = id;
            db.CompanyLicenses.Add(license);
        }
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task An_archived_company_is_blocked()
    {
        var (service, db) = Build();
        await Seed(db, 1, archived: true, new CompanyLicense { RemoteAccessEnabled = true, RemoteAccessExpiresAtUtc = DateTime.UtcNow.AddDays(30) });

        Assert.Equal(AccessDecision.CompanyArchived, await service.CheckAsync(1, null, default));
    }

    [Fact]
    public async Task An_expired_base_subscription_blocks_even_with_online_active()
    {
        var (service, db) = Build();
        await Seed(db, 1, license: new CompanyLicense
        {
            BaseExpiresAtUtc = DateTime.UtcNow.AddDays(-1),
            RemoteAccessEnabled = true,
            RemoteAccessExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        });

        Assert.Equal(AccessDecision.SubscriptionExpired, await service.CheckAsync(1, null, default));
    }

    [Fact]
    public async Task A_company_without_a_base_date_is_not_blocked_by_it()
    {
        var (service, db) = Build();
        await Seed(db, 1, license: new CompanyLicense { RemoteAccessEnabled = true, RemoteAccessExpiresAtUtc = DateTime.UtcNow.AddDays(30) });

        Assert.Equal(AccessDecision.Allowed, await service.CheckAsync(1, null, default));
    }

    [Fact]
    public async Task Active_base_and_online_lets_any_device_in()
    {
        var (service, db) = Build();
        await Seed(db, 1, license: new CompanyLicense
        {
            BaseExpiresAtUtc = DateTime.UtcNow.AddDays(10),
            RemoteAccessEnabled = true,
            RemoteAccessExpiresAtUtc = DateTime.UtcNow.AddDays(10)
        });

        Assert.Equal(AccessDecision.Allowed, await service.CheckAsync(1, null, default));
    }

    [Fact]
    public async Task Without_online_an_unregistered_device_is_refused()
    {
        var (service, db) = Build();
        await Seed(db, 1, license: new CompanyLicense { BaseExpiresAtUtc = DateTime.UtcNow.AddDays(10) });

        Assert.Equal(AccessDecision.DeviceNotRegistered, await service.CheckAsync(1, null, default));
        Assert.Equal(AccessDecision.DeviceNotRegistered, await service.CheckAsync(1, "unknown-key", default));
    }

    [Fact]
    public async Task A_local_installation_ignores_the_base_date_and_needs_a_valid_key()
    {
        var (service, db) = Build(local: true);
        await Seed(db, 1, license: new CompanyLicense { BaseExpiresAtUtc = DateTime.UtcNow.AddDays(-30) });
        Assert.Equal(AccessDecision.LicenseRequired, await service.CheckAsync(1, null, default));

        var (service2, db2) = Build(local: true);
        await Seed(db2, 1, license: new CompanyLicense { LicenseKeyExpiresAtUtc = DateTime.UtcNow.AddDays(30) });
        // The key opens the installation; each computer still has to be registered.
        Assert.Equal(AccessDecision.DeviceNotRegistered, await service2.CheckAsync(1, null, default));
        db2.TrustedDevices.Add(new TrustedDevice { CompanyId = 1, Name = "Kassa", KeyHash = SecretHash.Sha256Hex("key"), IsActive = true });
        await db2.SaveChangesAsync();
        Assert.Equal(AccessDecision.Allowed, await service2.CheckAsync(1, "key", default));
    }

    [Fact]
    public async Task Invalidating_a_company_makes_the_new_state_visible_at_once()
    {
        var (service, db) = Build();
        await Seed(db, 1, license: new CompanyLicense { BaseExpiresAtUtc = DateTime.UtcNow.AddDays(10), RemoteAccessEnabled = true, RemoteAccessExpiresAtUtc = DateTime.UtcNow.AddDays(10) });
        Assert.Equal(AccessDecision.Allowed, await service.CheckAsync(1, null, default));

        db.Companies.Single(c => c.Id == 1).IsArchived = true;
        await db.SaveChangesAsync();
        service.Invalidate(1);

        Assert.Equal(AccessDecision.CompanyArchived, await service.CheckAsync(1, null, default));
    }
}

public class ArchiveCompanyTests
{
    private static (SetCompanyArchivedCommandHandler Handler, ICompanyRepository Repo, IDeviceAccessService Access) Build(Company? company, bool superAdmin = true)
    {
        var repo = Substitute.For<ICompanyRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(company);
        var user = Substitute.For<ICurrentUserService>();
        user.IsSuperAdmin.Returns(superAdmin);
        var access = Substitute.For<IDeviceAccessService>();
        return (new SetCompanyArchivedCommandHandler(repo, user, access), repo, access);
    }

    private static Company Co(string code = "ACME") => new() { Id = 7, Name = "Acme", CompanyCode = code, CountryCode = "AZ" };

    [Fact]
    public async Task Only_the_platform_admin_may_archive()
    {
        var (handler, repo, _) = Build(Co(), superAdmin: false);
        var result = await handler.Handle(new SetCompanyArchivedCommand(7, true), default);
        Assert.False(result.Success);
        await repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_platforms_own_company_cannot_be_archived()
    {
        var company = Co(PlatformCompany.Code);
        var (handler, _, _) = Build(company);
        var result = await handler.Handle(new SetCompanyArchivedCommand(7, true), default);
        Assert.False(result.Success);
        Assert.False(company.IsArchived);
    }

    [Fact]
    public async Task Archiving_stamps_the_date_and_drops_cached_access()
    {
        var company = Co();
        var (handler, repo, access) = Build(company);

        var result = await handler.Handle(new SetCompanyArchivedCommand(7, true), default);

        Assert.True(result.Success);
        Assert.True(company.IsArchived);
        Assert.NotNull(company.ArchivedAtUtc);
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        access.Received(1).Invalidate(7);
    }

    [Fact]
    public async Task Restoring_clears_the_flag_and_the_date()
    {
        var company = Co();
        company.IsArchived = true;
        company.ArchivedAtUtc = DateTime.UtcNow;
        var (handler, _, _) = Build(company);

        await handler.Handle(new SetCompanyArchivedCommand(7, false), default);

        Assert.False(company.IsArchived);
        Assert.Null(company.ArchivedAtUtc);
    }

    [Fact]
    public async Task A_missing_company_is_reported()
    {
        var (handler, _, _) = Build(null);
        Assert.False((await handler.Handle(new SetCompanyArchivedCommand(99, true), default)).Success);
    }
}
