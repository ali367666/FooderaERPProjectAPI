using Application.Auth.Commands.RefreshToken;
using Application.Auth.Dtos;
using Application.Auth.Dtos.Responce;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.License;
using Application.Notifications.Commands.MarkAllRead;
using Application.PlatformContacts.Commands.SavePlatformContact;
using Application.PlatformContacts.Dtos.Request;
using Application.PlatformContacts.Dtos.Response;
using Application.PlatformContacts.Queries.GetPlatformContact;
using AutoMapper;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class LicenseQueriesTests
{
    private static ICurrentUserService User(bool superAdmin, int companyId = 1)
    {
        var u = Substitute.For<ICurrentUserService>();
        u.IsSuperAdmin.Returns(superAdmin);
        u.CompanyId.Returns(companyId);
        return u;
    }

    [Fact]
    public async Task Only_a_platform_admin_can_read_a_company_licence()
    {
        var repo = Substitute.For<ILicenseRepository>();
        var handler = new GetCompanyLicenseQueryHandler(repo, User(false));
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new GetCompanyLicenseQuery(1), default));
    }

    [Fact]
    public async Task The_licence_detail_lists_payments_and_devices_with_prices()
    {
        var repo = Substitute.For<ILicenseRepository>();
        repo.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanyLicense { CompanyId = 1, MonthlyPrice = 50, BaseMonthlyPrice = 80 });
        repo.GetPaymentsAsync(1, Arg.Any<CancellationToken>()).Returns(new List<LicensePayment>
        {
            new() { Id = 1, Months = 2, Amount = 100, Kind = Domain.Enums.LicensePaymentKind.Base }
        });
        repo.GetDevicesAsync(1, Arg.Any<CancellationToken>()).Returns(new List<TrustedDevice>
        {
            new() { Id = 5, Name = "Kassa 1", KeyHash = "x", IsActive = true }
        });
        var result = await new GetCompanyLicenseQueryHandler(repo, User(true)).Handle(new GetCompanyLicenseQuery(1), default);
        Assert.Equal(50, result.MonthlyPrice);
        Assert.Equal(80, result.BaseMonthlyPrice);
        Assert.Equal("Base", Assert.Single(result.Payments).Kind);
        Assert.Equal("Kassa 1", Assert.Single(result.Devices).Name);
    }

    [Fact]
    public async Task A_company_without_a_licence_gets_an_inactive_cloud_status()
    {
        var repo = Substitute.For<ILicenseRepository>();
        var deployment = Substitute.For<IDeploymentInfo>();
        deployment.IsLocal.Returns(false);
        var result = await new GetMyLicenseStatusQueryHandler(repo, User(false, 7), deployment, new DateLicenseKeyCheck()).Handle(new GetMyLicenseStatusQuery(null), default);
        Assert.Equal(7, result.CompanyId);
        Assert.Equal("Cloud", result.DeploymentType);
        Assert.False(result.RemoteAccessActive);
        Assert.False(result.DeviceRegistered);
        Assert.Null(result.DaysLeft);
        Assert.False(result.IsLocalInstallation);
    }

    [Fact]
    public async Task A_device_of_another_company_is_not_registered_here()
    {
        var repo = Substitute.For<ILicenseRepository>();
        var key = "device-key";
        repo.GetActiveDeviceByKeyHashAsync(SecretHash.Sha256Hex(key), Arg.Any<CancellationToken>())
            .Returns(new TrustedDevice { CompanyId = 99, Name = "d", KeyHash = "h" });
        var handler = new GetMyLicenseStatusQueryHandler(repo, User(false, 1), Substitute.For<IDeploymentInfo>(), new DateLicenseKeyCheck());
        Assert.False((await handler.Handle(new GetMyLicenseStatusQuery(key), default)).DeviceRegistered);
    }

    [Fact]
    public async Task A_device_of_this_company_is_registered()
    {
        var repo = Substitute.For<ILicenseRepository>();
        var key = "device-key";
        repo.GetActiveDeviceByKeyHashAsync(SecretHash.Sha256Hex(key), Arg.Any<CancellationToken>())
            .Returns(new TrustedDevice { CompanyId = 1, Name = "d", KeyHash = "h" });
        var handler = new GetMyLicenseStatusQueryHandler(repo, User(false, 1), Substitute.For<IDeploymentInfo>(), new DateLicenseKeyCheck());
        Assert.True((await handler.Handle(new GetMyLicenseStatusQuery(key), default)).DeviceRegistered);
    }

    [Fact]
    public async Task A_local_licence_counts_days_down_to_the_key_expiry()
    {
        var repo = Substitute.For<ILicenseRepository>();
        repo.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanyLicense
        {
            CompanyId = 1,
            DeploymentType = Domain.Enums.DeploymentType.Local,
            LicenseKeyExpiresAtUtc = DateTime.UtcNow.AddDays(10).AddHours(1)
        });
        var result = await new GetMyLicenseStatusQueryHandler(repo, User(false), Substitute.For<IDeploymentInfo>(), new DateLicenseKeyCheck()).Handle(new GetMyLicenseStatusQuery(null), default);
        Assert.Equal(11, result.DaysLeft);
    }
}

public class PlatformContactTests
{
    private static ICurrentUserService User(bool superAdmin)
    {
        var u = Substitute.For<ICurrentUserService>();
        u.IsSuperAdmin.Returns(superAdmin);
        return u;
    }

    private static IMapper Mapper()
    {
        var mapper = Substitute.For<IMapper>();
        mapper.Map<PlatformContactResponse>(Arg.Any<PlatformContact>())
            .Returns(c => new PlatformContactResponse { Name = ((PlatformContact)c[0]).Name });
        return mapper;
    }

    [Fact]
    public async Task Only_a_super_admin_can_save_contacts()
    {
        var repo = Substitute.For<IPlatformContactRepository>();
        var handler = new SavePlatformContactCommandHandler(repo, User(false), Mapper());
        await Assert.ThrowsAsync<BadRequestException>(() =>
            handler.Handle(new SavePlatformContactCommand(new SavePlatformContactRequest { Name = "x" }), default));
        await repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_first_save_creates_the_contact_and_blank_fields_become_null()
    {
        var repo = Substitute.For<IPlatformContactRepository>();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((PlatformContact?)null);
        PlatformContact? added = null;
        await repo.AddAsync(Arg.Do<PlatformContact>(c => added = c), Arg.Any<CancellationToken>());
        var handler = new SavePlatformContactCommandHandler(repo, User(true), Mapper());

        var result = await handler.Handle(new SavePlatformContactCommand(new SavePlatformContactRequest
        {
            Name = "  Foodera  ",
            Phone = " +994 ",
            Email = "   ",
            Website = null
        }), default);

        Assert.NotNull(added);
        Assert.Equal("Foodera", added!.Name);
        Assert.Equal("+994", added.Phone);
        Assert.Null(added.Email);
        Assert.Null(added.Website);
        Assert.Equal("Foodera", result.Name);
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Saving_again_updates_the_existing_contact()
    {
        var repo = Substitute.For<IPlatformContactRepository>();
        var existing = new PlatformContact { Name = "Old", Phone = "1" };
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns(existing);
        var handler = new SavePlatformContactCommandHandler(repo, User(true), Mapper());

        await handler.Handle(new SavePlatformContactCommand(new SavePlatformContactRequest { Name = "New" }), default);

        Assert.Equal("New", existing.Name);
        Assert.Null(existing.Phone);
        Assert.NotNull(existing.LastModifiedAtUtc);
        await repo.DidNotReceive().AddAsync(Arg.Any<PlatformContact>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reading_contacts_returns_null_when_none_saved()
    {
        var repo = Substitute.For<IPlatformContactRepository>();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns((PlatformContact?)null);
        var handler = new GetPlatformContactQueryHandler(repo, Mapper());
        Assert.Null(await handler.Handle(new GetPlatformContactQuery(), default));
    }

    [Fact]
    public async Task Reading_contacts_maps_the_saved_one()
    {
        var repo = Substitute.For<IPlatformContactRepository>();
        repo.GetAsync(Arg.Any<CancellationToken>()).Returns(new PlatformContact { Name = "Foodera" });
        var handler = new GetPlatformContactQueryHandler(repo, Mapper());
        Assert.Equal("Foodera", (await handler.Handle(new GetPlatformContactQuery(), default))!.Name);
    }
}

public class NotificationAndRefreshTokenTests
{
    [Fact]
    public async Task Marking_all_read_needs_a_signed_in_user()
    {
        var repo = Substitute.For<INotificationRepository>();
        var user = Substitute.For<ICurrentUserService>();
        user.UserId.Returns(0);
        var result = await new MarkAllNotificationsReadCommandHandler(repo, user).Handle(new MarkAllNotificationsReadCommand(5), default);
        Assert.False(result.Success);
        await repo.DidNotReceive().MarkAllReadAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(0, null)]
    [InlineData(null, null)]
    public async Task Marking_all_read_scopes_to_a_positive_company_only(int? requested, int? expected)
    {
        var repo = Substitute.For<INotificationRepository>();
        repo.MarkAllReadAsync(3, expected, Arg.Any<CancellationToken>()).Returns(4);
        var user = Substitute.For<ICurrentUserService>();
        user.UserId.Returns(3);
        var result = await new MarkAllNotificationsReadCommandHandler(repo, user).Handle(new MarkAllNotificationsReadCommand(requested), default);
        Assert.True(result.Success);
        Assert.Equal(4, result.Data);
    }

    private static (RefreshTokenCommandHandler Handler, IRefreshTokenRepository Tokens, Microsoft.AspNetCore.Identity.UserManager<User> Users, IAuthTokenIssuer Issuer) Build(RefreshToken? token, User? user)
    {
        var tokens = Substitute.For<IRefreshTokenRepository>();
        tokens.GetByTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(token);
        var users = IdentityMocks.UserManager();
        users.FindByIdAsync(Arg.Any<string>()).Returns(user);
        var issuer = Substitute.For<IAuthTokenIssuer>();
        issuer.IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new LoginResponse { AccessToken = "new" });
        return (new RefreshTokenCommandHandler(tokens, users, issuer, NullLogger<RefreshTokenCommandHandler>.Instance), tokens, users, issuer);
    }

    private static RefreshTokenCommand Cmd() => new() { Request = new RefreshTokenRequest { RefreshToken = "t" }, IpAddress = "1.2.3.4" };

    private static RefreshToken Active() => new() { UserId = 1, Token = "t", ExpiresAt = DateTime.UtcNow.AddDays(1) };

    [Fact]
    public async Task An_unknown_token_is_refused()
    {
        var (h, _, _, issuer) = Build(null, new User { Id = 1, IsActive = true });
        Assert.False((await h.Handle(Cmd(), default)).Success);
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_revoked_token_is_refused()
    {
        var token = Active();
        token.IsRevoked = true;
        var (h, _, _, issuer) = Build(token, new User { Id = 1, IsActive = true });
        Assert.False((await h.Handle(Cmd(), default)).Success);
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_expired_token_is_refused()
    {
        var token = Active();
        token.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        var (h, _, _, _) = Build(token, new User { Id = 1, IsActive = true });
        Assert.False((await h.Handle(Cmd(), default)).Success);
    }

    [Fact]
    public async Task A_disabled_user_cannot_refresh_and_the_token_stays_untouched()
    {
        var token = Active();
        var (h, tokens, _, issuer) = Build(token, new User { Id = 1, IsActive = false });
        Assert.False((await h.Handle(Cmd(), default)).Success);
        Assert.False(token.IsRevoked);
        await tokens.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_good_refresh_revokes_the_old_token_and_issues_a_new_one()
    {
        var token = Active();
        var (h, tokens, _, issuer) = Build(token, new User { Id = 1, IsActive = true });
        var result = await h.Handle(Cmd(), default);
        Assert.True(result.Success);
        Assert.Equal("new", result.Data!.AccessToken);
        Assert.True(token.IsRevoked);
        Assert.Equal("1.2.3.4", token.RevokedByIp);
        Assert.NotNull(token.RevokedAt);
        await tokens.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await issuer.Received(1).IssueForUserAsync(Arg.Any<User>(), "1.2.3.4", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_used_token_cannot_be_refreshed_twice()
    {
        var token = Active();
        var (h, _, _, _) = Build(token, new User { Id = 1, IsActive = true });
        Assert.True((await h.Handle(Cmd(), default)).Success);
        Assert.False((await h.Handle(Cmd(), default)).Success);
    }
}
