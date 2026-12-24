using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.IdentityAdmin;
using Domain.Constants;
using Domain.Entities;
using Infrastructure.Identity;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Who may create, change, see and give roles to whom: the tenant walls around users, roles and permissions.</summary>
public class IdentityAdminServiceTests
{
    private const int Mine = 1;
    private const int Other = 2;

    private readonly AppDbContext _db;
    private readonly UserManager<User> _users;
    private readonly RoleManager<AppRole> _roles;
    private readonly ICurrentUserService _current = Substitute.For<ICurrentUserService>();
    private readonly IdentityAdminService _service;

    public IdentityAdminServiceTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<AppDbContext>(new InMemoryAppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options));
        services.AddIdentity<User, AppRole>(o => { o.Password.RequireDigit = true; o.Password.RequiredLength = 6; o.Password.RequireNonAlphanumeric = false; o.Password.RequireUppercase = false; o.User.RequireUniqueEmail = false; })
            .AddEntityFrameworkStores<AppDbContext>();
        var provider = services.BuildServiceProvider();
        _db = provider.GetRequiredService<AppDbContext>();
        _users = provider.GetRequiredService<UserManager<User>>();
        _roles = provider.GetRequiredService<RoleManager<AppRole>>();

        _db.Companies.Add(new Company { Id = Mine, CompanyCode = "C1", CountryCode = "AZ", Name = "Mənim" });
        _db.Companies.Add(new Company { Id = Other, CompanyCode = "C2", CountryCode = "AZ", Name = "Başqa" });
        _db.SaveChanges();

        var companies = Substitute.For<ICompanyRepository>();
        companies.ExistsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        _current.CompanyId.Returns(Mine);
        _current.IsSuperAdmin.Returns(false);
        _service = new IdentityAdminService(_users, _roles, _db, companies, Substitute.For<IEmployeeRepository>(), _current, new PlainStaffSecretHasher());
    }

    private AppRole Role(string name, int? companyId)
    {
        var role = new AppRole { Name = name, NormalizedName = name.ToUpperInvariant(), CompanyId = companyId };
        _db.Roles.Add(role);
        _db.SaveChanges();
        return role;
    }

    private async Task<User> User(string name, int companyId, string code, params AppRole[] roles)
    {
        var user = new User { UserName = name, FullName = name, CompanyId = companyId, Code = code, IsActive = true };
        Assert.True((await _users.CreateAsync(user)).Succeeded);
        foreach (var role in roles)
            _db.UserRoles.Add(new IdentityUserRole<int> { UserId = user.Id, RoleId = role.Id });
        await _db.SaveChangesAsync();
        return user;
    }

    private static CreateUserAdminRequest NewUser(string name = "ali", string? code = "1234") =>
        new() { UserName = name, Code = code, CompanyId = Mine };

    private static UpdateUserAdminRequest Edit(string name, string? code = "1234") =>
        new() { UserName = name, Code = code, CompanyId = Mine, IsActive = true };

    // ---- the two global roles that no tenant may touch ----

    [Fact]
    public async Task A_tenant_admin_neither_sees_nor_changes_a_company_super_admin()
    {
        var owner = await User("owner", Mine, "9999", Role(AppRoles.CompanySuperAdmin, null));
        await User("waiter", Mine, "1111");

        var listed = await _service.GetUsersAsync(null);

        Assert.Equal(new[] { "waiter" }, listed.Select(u => u.UserName));
        Assert.Null(await _service.GetUserByIdAsync(owner.Id));
        Assert.Equal("İstifadəçi tapılmadı.", (await _service.UpdateUserAsync(owner.Id, Edit("owner", "9999"))).Error);
        Assert.Equal("İstifadəçi tapılmadı.", (await _service.DeleteUserAsync(owner.Id)).Error);
        Assert.NotNull(await _users.FindByIdAsync(owner.Id.ToString()));
    }

    [Fact]
    public async Task The_platform_super_admin_sees_and_manages_every_company()
    {
        _current.IsSuperAdmin.Returns(true);
        await User("a", Mine, "1111");
        var foreign = await User("b", Other, "2222");

        Assert.Equal(2, (await _service.GetUsersAsync(null)).Count);
        Assert.Equal(new[] { "b" }, (await _service.GetUsersAsync(Other)).Select(u => u.UserName));
        Assert.NotNull(await _service.GetUserByIdAsync(foreign.Id));
        Assert.True((await _service.DeleteUserAsync(foreign.Id)).Ok);
    }

    [Fact]
    public async Task A_tenant_admin_cannot_reach_a_user_of_another_company()
    {
        var foreign = await User("b", Other, "2222");
        var ownRole = Role("Ofisiant", Mine);

        Assert.Empty(await _service.GetUsersAsync(Other));                      // the filter cannot widen the company
        Assert.Null(await _service.GetUserByIdAsync(foreign.Id));
        Assert.False((await _service.UpdateUserAsync(foreign.Id, Edit("b", "2222"))).Ok);
        Assert.False((await _service.DeleteUserAsync(foreign.Id)).Ok);
        Assert.False((await _service.AssignUserRoleAsync(new AssignUserRoleRequest { UserId = foreign.Id, RoleId = ownRole.Id })).Ok);
        Assert.False((await _service.RemoveUserRoleAsync(new RemoveUserRoleRequest { UserId = foreign.Id, RoleId = ownRole.Id })).Ok);
    }

    // ---- creating a user ----

    [Fact]
    public async Task A_new_user_always_lands_in_the_callers_company()
    {
        var request = NewUser();
        request.CompanyId = Other;                                              // a tenant cannot choose

        var (ok, id, _, _) = await _service.CreateUserAsync(request);

        Assert.True(ok);
        Assert.Equal(Mine, (await _users.FindByIdAsync(id!.Value.ToString()))!.CompanyId);
    }

    [Fact]
    public async Task The_display_name_falls_back_to_the_username()
    {
        var (_, id, _, _) = await _service.CreateUserAsync(NewUser("leyla"));

        Assert.Equal("leyla", (await _users.FindByIdAsync(id!.Value.ToString()))!.FullName);
    }

    [Fact]
    public async Task A_username_an_email_or_a_code_already_taken_is_refused_with_the_field()
    {
        var first = NewUser("ali");
        first.Email = "ali@x.az";
        Assert.True((await _service.CreateUserAsync(first)).Ok);

        var sameName = await _service.CreateUserAsync(NewUser("ALI", "5555"));
        var sameEmail = NewUser("veli", "6666");
        sameEmail.Email = "ALI@x.az";
        var sameCode = await _service.CreateUserAsync(NewUser("sabir", "1234"));

        Assert.Contains("UserName", sameName.FieldErrors!.Keys);
        Assert.Contains("Email", (await _service.CreateUserAsync(sameEmail)).FieldErrors!.Keys);
        Assert.Contains("Code", sameCode.FieldErrors!.Keys);
    }

    [Fact]
    public async Task The_same_code_in_another_company_is_allowed()
    {
        await User("b", Other, "1234");

        Assert.True((await _service.CreateUserAsync(NewUser("ali", "1234"))).Ok);
    }

    [Theory]
    [InlineData("12a4")]
    [InlineData("123456789012345678901")]
    public async Task A_restaurant_code_is_digits_only_and_at_most_twenty(string code)
    {
        var result = await _service.CreateUserAsync(NewUser("ali", code));

        Assert.False(result.Ok);
        Assert.Contains("Code", result.FieldErrors!.Keys);
    }

    [Fact]
    public async Task A_store_company_may_use_letters_in_the_code()
    {
        _db.CompanySettings.Add(new CompanySettings { CompanyId = Mine, ModuleDataSecimi = true });
        await _db.SaveChangesAsync();

        Assert.True((await _service.CreateUserAsync(NewUser("ali", "AB12"))).Ok);
    }

    [Fact]
    public async Task A_user_with_a_door_open_needs_a_code_and_cannot_have_both_doors()
    {
        var noCode = NewUser("ali", null);
        var both = NewUser("veli");
        both.CanAccessFrontOffice = true;                                        // the admin panel is on by default

        Assert.Contains("Code", (await _service.CreateUserAsync(noCode)).FieldErrors!.Keys);
        Assert.False((await _service.CreateUserAsync(both)).Ok);
    }

    [Fact]
    public async Task A_branch_of_another_company_cannot_be_chosen()
    {
        _db.Restaurants.Add(new Restaurant { Id = 50, CompanyId = Other, Name = "Başqa filial" });
        await _db.SaveChangesAsync();
        var request = NewUser();
        request.WorkplaceType = Domain.Enums.EmployeeWorkplaceType.Restaurant;

        Assert.Contains("RestaurantId", (await _service.CreateUserAsync(request)).FieldErrors!.Keys);
        request.RestaurantId = 50;
        Assert.Equal("Filial bu şirkətdə tapılmadı.", (await _service.CreateUserAsync(request)).Error);
    }

    [Fact]
    public async Task A_tenant_can_give_own_roles_but_not_a_foreign_or_a_global_super_admin_role()
    {
        var own = Role("Ofisiant", Mine);
        var foreign = Role("Ofisiant", Other);
        var global = Role(AppRoles.CompanySuperAdmin, null);
        var request = NewUser();
        request.RoleIds = new List<int> { own.Id, foreign.Id, global.Id };

        var (_, id, _, _) = await _service.CreateUserAsync(request);

        var roleIds = _db.UserRoles.Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToList();
        Assert.Equal(new[] { own.Id }, roleIds);
    }

    [Fact]
    public async Task Only_the_platform_super_admin_can_hand_out_the_company_super_admin_role()
    {
        var global = Role(AppRoles.CompanySuperAdmin, null);
        _current.IsSuperAdmin.Returns(true);
        var request = NewUser();
        request.RoleIds = new List<int> { global.Id };

        var (_, id, _, _) = await _service.CreateUserAsync(request);

        Assert.Contains(global.Id, _db.UserRoles.Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToList());
    }

    [Fact]
    public async Task A_new_user_gets_the_companys_USER_role_when_it_has_one()
    {
        var basic = Role("User", Mine);

        var (_, id, _, _) = await _service.CreateUserAsync(NewUser());

        Assert.Contains(basic.Id, _db.UserRoles.Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToList());
    }

    // ---- changing a user ----

    [Fact]
    public async Task Saving_the_roles_swaps_the_companys_own_and_ignores_a_foreign_one()
    {
        var waiter = Role("Ofisiant", Mine);
        var cook = Role("Aşpaz", Mine);
        var foreign = Role("Aşpaz", Other);
        var user = await User("ali", Mine, "1234", waiter);
        var edit = Edit("ali");
        edit.RoleIds = new List<int> { cook.Id, foreign.Id };

        var saved = await _service.UpdateUserAsync(user.Id, edit);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(new[] { cook.Id }, _db.UserRoles.Where(ur => ur.UserId == user.Id).Select(ur => ur.RoleId).ToList());
    }

    [Fact]
    public async Task Without_a_role_list_the_roles_are_left_alone()
    {
        var waiter = Role("Ofisiant", Mine);
        var user = await User("ali", Mine, "1234", waiter);

        Assert.True((await _service.UpdateUserAsync(user.Id, Edit("ali"))).Ok);

        Assert.Single(_db.UserRoles.Where(ur => ur.UserId == user.Id));
    }

    [Fact]
    public async Task Changing_a_username_or_code_to_one_in_use_is_refused_but_keeping_your_own_is_fine()
    {
        var ali = await User("ali", Mine, "1234");
        await User("veli", Mine, "5678");

        Assert.True((await _service.UpdateUserAsync(ali.Id, Edit("ali", "1234"))).Ok);
        Assert.Contains("UserName", (await _service.UpdateUserAsync(ali.Id, Edit("veli", "1234"))).FieldErrors!.Keys);
        Assert.Contains("Code", (await _service.UpdateUserAsync(ali.Id, Edit("ali", "5678"))).FieldErrors!.Keys);
    }

    [Fact]
    public async Task A_new_password_replaces_the_old_one()
    {
        var user = new User { UserName = "ali", FullName = "ali", CompanyId = Mine, Code = "1234" };
        await _users.CreateAsync(user, "abc123");
        var edit = Edit("ali");
        edit.Password = "xyz789";

        Assert.True((await _service.UpdateUserAsync(user.Id, edit)).Ok);

        var saved = (await _users.FindByIdAsync(user.Id.ToString()))!;
        Assert.True(await _users.CheckPasswordAsync(saved, "xyz789"));
        Assert.False(await _users.CheckPasswordAsync(saved, "abc123"));
    }

    // ---- roles ----

    [Fact]
    public async Task The_reserved_names_cannot_be_used_for_a_company_role()
    {
        Assert.Equal("Bu rol adı sistem üçün ayrılıb.", (await _service.CreateRoleAsync(new CreateRoleRequest { Name = "superadmin" })).Error);
        Assert.Equal("Bu rol adı sistem üçün ayrılıb.", (await _service.CreateRoleAsync(new CreateRoleRequest { Name = " CompanySuperAdmin " })).Error);

        var role = Role("Ofisiant", Mine);
        Assert.Equal("Bu rol adı sistem üçün ayrılıb.", (await _service.UpdateRoleAsync(role.Id, new UpdateRoleRequest { Name = "SuperAdmin" })).Error);
    }

    [Fact]
    public async Task A_role_name_is_unique_inside_a_company_only()
    {
        Role("Ofisiant", Other);

        Assert.True((await _service.CreateRoleAsync(new CreateRoleRequest { Name = "Ofisiant" })).Ok);
        Assert.Equal("Bu adda rol artıq mövcuddur.", (await _service.CreateRoleAsync(new CreateRoleRequest { Name = "OFISIANT" })).Error);
        Assert.False((await _service.CreateRoleAsync(new CreateRoleRequest { Name = "  " })).Ok);
    }

    [Fact]
    public async Task A_tenant_creates_roles_in_its_own_company_whatever_the_form_says()
    {
        var (_, id, _) = await _service.CreateRoleAsync(new CreateRoleRequest { Name = "Kassir", CompanyId = Other });

        Assert.Equal(Mine, _db.Roles.Single(r => r.Id == id).CompanyId);
    }

    [Fact]
    public async Task Another_companys_role_cannot_be_read_renamed_or_deleted()
    {
        var foreign = Role("Ofisiant", Other);

        Assert.Null(await _service.GetRoleByIdAsync(foreign.Id));
        Assert.False((await _service.UpdateRoleAsync(foreign.Id, new UpdateRoleRequest { Name = "X" })).Ok);
        Assert.False((await _service.DeleteRoleAsync(foreign.Id)).Ok);
        Assert.Empty(await _service.GetRolesAsync(Other));
    }

    [Fact]
    public async Task The_Admin_role_cannot_be_deleted_and_an_ordinary_one_can()
    {
        var admin = Role(AppRoles.Admin, Mine);
        var waiter = Role("Ofisiant", Mine);

        Assert.False((await _service.DeleteRoleAsync(admin.Id)).Ok);
        Assert.True((await _service.DeleteRoleAsync(waiter.Id)).Ok);
        Assert.Null(await _db.Roles.FindAsync(waiter.Id));
    }

    [Fact]
    public async Task A_global_role_keeps_its_name_but_its_pin_setting_can_change()
    {
        _current.IsSuperAdmin.Returns(true);
        var global = Role(AppRoles.CompanySuperAdmin, null);

        Assert.False((await _service.UpdateRoleAsync(global.Id, new UpdateRoleRequest { Name = "Başqa" })).Ok);
        Assert.True((await _service.UpdateRoleAsync(global.Id, new UpdateRoleRequest { Name = AppRoles.CompanySuperAdmin, RequiresRotatingPin = true })).Ok);
        Assert.False((await _service.DeleteRoleAsync(global.Id)).Ok);
    }

    [Fact]
    public async Task The_role_list_is_the_companys_own_and_the_template_only_for_the_platform_admin()
    {
        Role("Mənim", Mine);
        Role("Onun", Other);
        Role(AppRoles.CompanySuperAdmin, null);
        Role(AppRoles.Admin, null);

        Assert.Equal(new[] { "Mənim" }, (await _service.GetRolesAsync()).Select(r => r.Name));

        _current.IsSuperAdmin.Returns(true);
        Assert.Equal(new[] { AppRoles.CompanySuperAdmin, "Onun" }, (await _service.GetRolesAsync(Other)).Select(r => r.Name));
    }

    // ---- assigning roles one by one ----

    [Fact]
    public async Task A_role_is_given_once_and_taken_back()
    {
        var role = Role("Ofisiant", Mine);
        var user = await User("ali", Mine, "1234");
        var request = new AssignUserRoleRequest { UserId = user.Id, RoleId = role.Id };

        Assert.True((await _service.AssignUserRoleAsync(request)).Ok);
        Assert.Equal("İstifadəçidə bu rol artıq var.", (await _service.AssignUserRoleAsync(request)).Error);
        Assert.True((await _service.RemoveUserRoleAsync(new RemoveUserRoleRequest { UserId = user.Id, RoleId = role.Id })).Ok);
        Assert.Empty(_db.UserRoles.Where(ur => ur.UserId == user.Id));
    }

    [Fact]
    public async Task A_tenant_cannot_give_a_role_to_the_company_super_admin()
    {
        var owner = await User("owner", Mine, "9999", Role(AppRoles.CompanySuperAdmin, null));
        var role = Role("Ofisiant", Mine);

        var result = await _service.AssignUserRoleAsync(new AssignUserRoleRequest { UserId = owner.Id, RoleId = role.Id });

        Assert.False(result.Ok);
    }

    // ---- permissions ----

    private (Permission Normal, Permission PlatformOnly) SeedPermissions()
    {
        var normal = new Permission { Name = AppPermissions.OrdersServe, DisplayName = "x", Module = "Orders", Action = "Serve" };
        var platform = new Permission { Name = AppPermissions.CompanyView, DisplayName = "y", Module = "Company", Action = "View" };
        _db.Permissions.AddRange(normal, platform);
        _db.SaveChanges();
        _current.HasPermission(Arg.Any<string>()).Returns(true);
        return (normal, platform);
    }

    [Fact]
    public async Task A_tenant_can_never_grant_a_platform_only_permission()
    {
        var (normal, platform) = SeedPermissions();
        var role = Role("Ofisiant", Mine);

        var result = await _service.UpdateRolePermissionsAsync(role.Id, new List<int> { normal.Id, platform.Id });

        Assert.False(result.Ok);
        Assert.Empty(_db.RolePermissions.Where(x => x.RoleId == role.Id));
        Assert.DoesNotContain(platform.Name, (await _service.GetPermissionsAsync()).Select(p => p.Name));
    }

    [Fact]
    public async Task Permissions_are_saved_with_their_claims_and_an_unknown_one_is_refused()
    {
        var (normal, _) = SeedPermissions();
        var role = Role("Ofisiant", Mine);

        Assert.False((await _service.UpdateRolePermissionsAsync(role.Id, new List<int> { 999 })).Ok);
        Assert.True((await _service.UpdateRolePermissionsAsync(role.Id, new List<int> { normal.Id, normal.Id })).Ok);

        Assert.Equal(new[] { normal.Id }, await _service.GetRolePermissionIdsAsync(role.Id));
        Assert.Equal(new[] { normal.Name }, _db.RoleClaims.Where(c => c.RoleId == role.Id && c.ClaimType == "Permission").Select(c => c.ClaimValue).ToList());

        Assert.True((await _service.UpdateRolePermissionsAsync(role.Id, new List<int>())).Ok);
        Assert.Empty(_db.RoleClaims.Where(c => c.RoleId == role.Id));
    }

    [Fact]
    public async Task A_permission_the_caller_does_not_hold_is_not_offered_and_not_changed()
    {
        var (normal, _) = SeedPermissions();
        _current.HasPermission(Arg.Any<string>()).Returns(false);
        var role = Role("Ofisiant", Mine);
        _db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = normal.Id });
        await _db.SaveChangesAsync();

        Assert.Empty(await _service.GetPermissionsAsync());
        Assert.True((await _service.UpdateRolePermissionsAsync(role.Id, new List<int>())).Ok);

        Assert.Equal(new[] { normal.Id }, await _service.GetRolePermissionIdsAsync(role.Id));   // kept as it was
    }

    [Fact]
    public async Task The_permissions_of_another_companys_role_are_not_readable_or_writable()
    {
        var (normal, _) = SeedPermissions();
        var foreign = Role("Ofisiant", Other);

        Assert.Empty(await _service.GetRolePermissionIdsAsync(foreign.Id));
        Assert.False((await _service.UpdateRolePermissionsAsync(foreign.Id, new List<int> { normal.Id })).Ok);
    }

    // ---- company set-up and approval ----

    [Fact]
    public async Task A_new_company_gets_a_copy_of_the_Admin_template_once()
    {
        var template = Role(AppRoles.Admin, null);
        var permission = new Permission { Name = AppPermissions.OrdersServe, DisplayName = "x", Module = "Orders", Action = "Serve" };
        _db.Permissions.Add(permission);
        await _db.SaveChangesAsync();
        _db.RolePermissions.Add(new RolePermission { RoleId = template.Id, PermissionId = permission.Id });
        await _db.SaveChangesAsync();

        await _service.CloneDefaultRolesForCompanyAsync(Other);
        await _service.CloneDefaultRolesForCompanyAsync(Other);

        // A restaurant also gets its waiter and cashier, once.
        Assert.Equal(new[] { AppRoles.Admin, AppRoles.Kassir, AppRoles.Ofisiant },
            _db.Roles.Where(r => r.CompanyId == Other).Select(r => r.Name).OrderBy(n => n).ToList());
        var clone = Assert.Single(_db.Roles.Where(r => r.CompanyId == Other && r.Name == AppRoles.Admin));
        Assert.Equal(new[] { permission.Id }, _db.RolePermissions.Where(x => x.RoleId == clone.Id).Select(x => x.PermissionId).ToList());
        Assert.Equal(new[] { permission.Name }, _db.RoleClaims.Where(c => c.RoleId == clone.Id).Select(c => c.ClaimValue).ToList());
    }

    [Fact]
    public async Task The_owner_account_needs_a_free_username_and_email_and_a_numeric_code()
    {
        await User("owner", Mine, "1111");

        Assert.NotNull(await _service.ValidateCompanySuperAdminAsync("owner", "new@x.az", "1234"));
        Assert.NotNull(await _service.ValidateCompanySuperAdminAsync("fresh", "new@x.az", "12ab"));
        Assert.Null(await _service.ValidateCompanySuperAdminAsync("fresh", "new@x.az", "1234"));
    }

    [Fact]
    public async Task Creating_the_owner_account_needs_the_template_role_and_gives_it()
    {
        Assert.False((await _service.CreateCompanySuperAdminAsync(Mine, "Sahib", "owner", "o@x.az", "1234")).Ok);

        var template = Role(AppRoles.CompanySuperAdmin, null);
        Assert.True((await _service.CreateCompanySuperAdminAsync(Mine, "Sahib", "owner", "o@x.az", "1234")).Ok);

        var owner = (await _users.FindByNameAsync("owner"))!;
        Assert.Equal("1234", owner.Code);
        Assert.Contains(template.Id, _db.UserRoles.Where(ur => ur.UserId == owner.Id).Select(ur => ur.RoleId).ToList());
    }

    private async Task<User> ApproverWith(string password, string? permission, int companyId = Mine, bool active = true)
    {
        var role = Role("Menecer" + Guid.NewGuid().ToString("N")[..4], companyId);
        if (permission is not null)
            _db.RoleClaims.Add(new IdentityRoleClaim<int> { RoleId = role.Id, ClaimType = "Permission", ClaimValue = permission });
        var user = new User { UserName = "boss" + Guid.NewGuid().ToString("N")[..4], FullName = "b", CompanyId = companyId, IsActive = active };
        Assert.True((await _users.CreateAsync(user, password)).Succeeded);
        _db.UserRoles.Add(new IdentityUserRole<int> { UserId = user.Id, RoleId = role.Id });
        await _db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task An_approver_must_have_the_right_password_company_and_permission()
    {
        var boss = await ApproverWith("abc123", "Orders.Cancel");
        var noPermission = await ApproverWith("abc123", null);
        var foreign = await ApproverWith("abc123", "Orders.Cancel", Other);
        var passive = await ApproverWith("abc123", "Orders.Cancel", active: false);

        Assert.Equal(boss.Id, (await _service.VerifyApproverAsync(Mine, boss.UserName!, "abc123", "Orders.Cancel")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, boss.UserName!, "wrong1", "Orders.Cancel")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, boss.UserName!, "abc123", "Orders.Delete")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, noPermission.UserName!, "abc123", "Orders.Cancel")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, foreign.UserName!, "abc123", "Orders.Cancel")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, passive.UserName!, "abc123", "Orders.Cancel")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, "", "abc123", "Orders.Cancel")).UserId);
        Assert.Null((await _service.VerifyApproverAsync(Mine, "nobody", "abc123", "Orders.Cancel")).UserId);
    }

    [Fact]
    public async Task Who_holds_a_permission_follows_the_roles_and_the_company_super_admin_holds_all()
    {
        var boss = await ApproverWith("abc123", "Orders.Cancel");
        var other = await ApproverWith("abc123", "Orders.Cancel", Other);
        var owner = await User("owner", Mine, "9999", Role(AppRoles.CompanySuperAdmin, null));

        Assert.True(await _service.UserHoldsPermissionAsync(boss.Id, Mine, "Orders.Cancel"));
        Assert.False(await _service.UserHoldsPermissionAsync(boss.Id, Mine, "Orders.Delete"));
        Assert.False(await _service.UserHoldsPermissionAsync(other.Id, Mine, "Orders.Cancel"));
        Assert.True(await _service.UserHoldsPermissionAsync(owner.Id, Mine, "Anything.At.All"));

        var holders = await _service.GetUserIdsWithPermissionAsync(Mine, "Orders.Cancel");
        Assert.Contains(boss.Id, holders);
        Assert.Contains(owner.Id, holders);
        Assert.DoesNotContain(other.Id, holders);
    }
}
