using Application.Auth.Commands.Login;
using Application.Auth.Commands.PosLogin;
using Application.Auth.Dtos.Requests;
using Application.Auth.Dtos.Responce;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Domain.Constants;
using Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

internal static class IdentityMocks
{
    public static UserManager<User> UserManager() =>
        Substitute.For<UserManager<User>>(Substitute.For<IUserStore<User>>(), null, null, null, null, null, null, null, null);
}

public class AdminLoginTests
{
    private static (LoginCommandHandler Handler, UserManager<User> Users, IAuthTokenIssuer Issuer) Build(User? user, params string[] roles)
    {
        var users = IdentityMocks.UserManager();
        users.FindByEmailAsync(Arg.Any<string>()).Returns(user);
        users.FindByNameAsync(Arg.Any<string>()).Returns(user);
        users.GetRolesAsync(Arg.Any<User>()).Returns(roles.ToList());
        var issuer = Substitute.For<IAuthTokenIssuer>();
        issuer.IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new LoginResponse { AccessToken = "tok" });
        return (new LoginCommandHandler(users, issuer, NullLogger<LoginCommandHandler>.Instance, NoCompanyAccounts()), users, issuer);
    }

    private static IUserRepository NoCompanyAccounts()
    {
        var repo = Substitute.For<IUserRepository>();
        repo.GetCompanySuperAdminsByCompanyCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new List<User>());
        return repo;
    }

    private static LoginCommand Cmd(string name = "u", string password = "1234") =>
        new() { Request = new LoginRequest { EmailOrUserName = name, Password = password } };

    private static User Staff(string? code = "1234") => new() { Id = 1, UserName = "u", Code = code, IsActive = true, CanAccessAdminPanel = true };

    [Fact]
    public async Task An_unknown_user_gets_the_generic_error()
    {
        var (handler, _, issuer) = Build(null);
        var result = await handler.Handle(Cmd(), default);
        Assert.False(result.Success);
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_company_code_with_the_super_admins_code_opens_that_company()
    {
        var users = IdentityMocks.UserManager();
        var repo = Substitute.For<IUserRepository>();
        var account = Staff("482193");
        repo.GetCompanySuperAdminsByCompanyCodeAsync("001", Arg.Any<CancellationToken>()).Returns(new List<User> { account });
        var issuer = Substitute.For<IAuthTokenIssuer>();
        issuer.IssueForUserAsync(account, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new LoginResponse { AccessToken = "tok" });
        var handler = new LoginCommandHandler(users, issuer, NullLogger<LoginCommandHandler>.Instance, repo);

        Assert.False((await handler.Handle(Cmd("001", "000000"), default)).Success);
        await users.Received(1).AccessFailedAsync(account);

        Assert.True((await handler.Handle(Cmd("001", "482193"), default)).Success);
    }

    [Fact]
    public async Task A_disabled_account_cannot_sign_in()
    {
        var user = Staff();
        user.IsActive = false;
        var (handler, _, issuer) = Build(user, "Waiter");
        Assert.False((await handler.Handle(Cmd(), default)).Success);
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Staff_sign_in_with_their_code_alone()
    {
        var (handler, users, issuer) = Build(Staff("4821"), "CompanySuperAdmin");
        var result = await handler.Handle(Cmd(password: " 4821 "), default);

        Assert.True(result.Success);
        await users.Received(1).ResetAccessFailedCountAsync(Arg.Any<User>());
        await issuer.Received(1).IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await users.DidNotReceive().CheckPasswordAsync(Arg.Any<User>(), Arg.Any<string>());
    }

    [Fact]
    public async Task A_wrong_code_counts_as_a_failed_attempt()
    {
        var (handler, users, issuer) = Build(Staff("4821"), "Waiter");
        var result = await handler.Handle(Cmd(password: "0000"), default);

        Assert.False(result.Success);
        await users.Received(1).AccessFailedAsync(Arg.Any<User>());
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_locked_out_user_is_refused_even_with_the_right_code()
    {
        var (handler, users, issuer) = Build(Staff("4821"), "Waiter");
        users.IsLockedOutAsync(Arg.Any<User>()).Returns(true);

        Assert.False((await handler.Handle(Cmd(password: "4821"), default)).Success);
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_platform_super_admin_uses_the_real_password()
    {
        var (handler, users, _) = Build(Staff("4821"), AppRoles.SuperAdmin);
        users.CheckPasswordAsync(Arg.Any<User>(), "S3cret!").Returns(true);

        Assert.True((await handler.Handle(Cmd(password: "S3cret!"), default)).Success);
        // The code is not accepted for the SuperAdmin.
        Assert.False((await handler.Handle(Cmd(password: "4821"), default)).Success);
    }

    [Fact]
    public async Task An_account_without_a_code_falls_back_to_its_password()
    {
        var (handler, users, _) = Build(Staff(null), "Manager");
        users.CheckPasswordAsync(Arg.Any<User>(), "pw").Returns(true);

        Assert.True((await handler.Handle(Cmd(password: "pw"), default)).Success);
    }

    [Fact]
    public async Task A_user_without_admin_panel_access_is_refused_after_the_credential_check()
    {
        var user = Staff("4821");
        user.CanAccessAdminPanel = false;
        var (handler, _, issuer) = Build(user, "Waiter");

        Assert.False((await handler.Handle(Cmd(password: "4821"), default)).Success);
        await issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }
}

public class PosLoginTests
{
    private sealed class Fixture
    {
        public IUserRepository UserRepo = Substitute.For<IUserRepository>();
        public IStaffCodeResolver Resolver = Substitute.For<IStaffCodeResolver>();
        public IWorkstationRepository Workstations = Substitute.For<IWorkstationRepository>();
        public ICompanySettingsRepository Settings = Substitute.For<ICompanySettingsRepository>();
        public UserManager<User> Users = IdentityMocks.UserManager();
        public IAuthTokenIssuer Issuer = Substitute.For<IAuthTokenIssuer>();

        public Fixture()
        {
            Issuer.IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new LoginResponse { AccessToken = "tok" });
        }

        public PosLoginCommandHandler Handler() =>
            new(UserRepo, Resolver, Workstations, Settings, Users, Issuer, NullLogger<PosLoginCommandHandler>.Instance);
    }

    private static User Cashier(bool frontOffice = true, bool active = true, int? restaurantId = 3) =>
        new() { Id = 9, CompanyId = 1, RestaurantId = restaurantId, IsActive = active, CanAccessFrontOffice = frontOffice };

    private static PosLoginCommand Cmd(string? code = "4821", int? restaurantId = null, int? workstationId = null, string? rfid = null) =>
        new() { Request = new PosLoginRequest { CompanyId = 1, Code = code, RfidCardId = rfid, RestaurantId = restaurantId, WorkstationId = workstationId } };

    [Fact]
    public async Task A_valid_code_signs_the_cashier_in()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier());

        var result = await f.Handler().Handle(Cmd(), default);

        Assert.True(result.Success);
        await f.Users.Received(1).ResetAccessFailedCountAsync(Arg.Any<User>());
    }

    [Fact]
    public async Task An_unknown_code_is_refused_with_the_generic_message()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await f.Handler().Handle(Cmd("0000"), default);

        Assert.False(result.Success);
        await f.Issuer.DidNotReceive().IssueForUserAsync(Arg.Any<User>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_user_without_front_office_access_cannot_use_the_pos()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier(frontOffice: false));
        Assert.False((await f.Handler().Handle(Cmd(), default)).Success);
    }

    [Fact]
    public async Task The_company_super_admin_may_use_the_pos_without_front_office_access()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier(frontOffice: false, restaurantId: null));
        f.Users.GetRolesAsync(Arg.Any<User>()).Returns(new List<string> { Domain.Constants.AppRoles.CompanySuperAdmin });

        Assert.True((await f.Handler().Handle(Cmd(restaurantId: 4), default)).Success);
    }

    [Fact]
    public async Task An_inactive_user_cannot_use_the_pos()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier(active: false));
        Assert.False((await f.Handler().Handle(Cmd(), default)).Success);
    }

    [Fact]
    public async Task A_cashier_of_another_branch_is_refused()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier(restaurantId: 3));
        Assert.False((await f.Handler().Handle(Cmd(restaurantId: 4), default)).Success);
        Assert.True((await f.Handler().Handle(Cmd(restaurantId: 3), default)).Success);
    }

    [Fact]
    public async Task A_head_office_user_without_a_branch_can_sign_in_at_any_branch_terminal()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier(restaurantId: null));

        Assert.True((await f.Handler().Handle(Cmd(restaurantId: 4), default)).Success);
    }

    [Fact]
    public async Task An_rfid_card_of_another_company_is_refused()
    {
        var f = new Fixture();
        f.UserRepo.GetByRfidCardIdAsync("card", Arg.Any<CancellationToken>()).Returns(new User { Id = 9, CompanyId = 2, IsActive = true, CanAccessFrontOffice = true });

        Assert.False((await f.Handler().Handle(Cmd(code: null, rfid: "card"), default)).Success);
    }

    [Fact]
    public async Task The_workstation_is_marked_as_seen_on_a_successful_login()
    {
        var f = new Fixture();
        f.Resolver.ResolveAsync(1, "4821", Arg.Any<CancellationToken>()).Returns(Cashier());

        await f.Handler().Handle(Cmd(workstationId: 12), default);

        await f.Workstations.Received(1).TouchLastSeenAsync(12, 1, Arg.Any<CancellationToken>());
    }
}
