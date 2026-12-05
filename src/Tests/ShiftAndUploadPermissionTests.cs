using System.Reflection;
using System.Security.Claims;
using API.Controllers;
using API.Extensions;
using Domain.Constants;
using Domain.Entities;
using Infrastructure.Identity;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Tests;

/// <summary>
/// Opening a shift and uploading a picture used to need only a sign-in. These tests pin the permission each now asks for, what the roles
/// start with, and that a company whose roles already existed keeps the ability to open a shift.
/// </summary>
public class ShiftAndUploadPermissionTests
{
    private static string? PolicyOf<T>(string action) =>
        typeof(T).GetMethod(action)!.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).FirstOrDefault(p => p is not null);

    // ---- what the endpoints ask for ----

    [Fact]
    public void Opening_a_shift_asks_for_its_own_permission_and_closing_still_asks_for_the_z_report()
    {
        Assert.Equal(AppPermissions.PosOpenShift, PolicyOf<ShiftsController>(nameof(ShiftsController.Open)));
        Assert.Equal(AppPermissions.PosZReport, PolicyOf<ShiftsController>(nameof(ShiftsController.Close)));
    }

    [Fact]
    public void Uploading_a_picture_asks_for_the_upload_policy()
    {
        Assert.Equal(AuthorizationExtensions.FileUploadPolicy, PolicyOf<FilesController>(nameof(FilesController.Upload)));
    }

    // ---- the policies themselves ----

    private static async Task<bool> Allowed(string policy, params string[] permissions)
    {
        var provider = new ServiceCollection().AddLogging().AddPermissionPolicies().BuildServiceProvider();
        var auth = provider.GetRequiredService<IAuthorizationService>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(permissions.Select(p => new Claim("Permission", p)), "test"));
        return (await auth.AuthorizeAsync(user, null, policy)).Succeeded;
    }

    [Theory]
    [InlineData("Menu.Update")]
    [InlineData("MenuItem.Update")]
    [InlineData("MenuCategory.Update")]
    [InlineData("CompanySettings.Update")]
    [InlineData("Company.Update")]
    public async Task Whoever_edits_a_menu_the_settings_or_the_company_may_upload(string permission)
    {
        // "Menu.Update" is not a real permission - it must not open the door just because it looks like one.
        var expected = permission != "Menu.Update";
        Assert.Equal(expected, await Allowed(AuthorizationExtensions.FileUploadPolicy, permission));
    }

    [Fact]
    public async Task A_user_with_unrelated_permissions_or_none_cannot_upload()
    {
        Assert.False(await Allowed(AuthorizationExtensions.FileUploadPolicy, AppPermissions.OrdersView, AppPermissions.PosZReport));
        Assert.False(await Allowed(AuthorizationExtensions.FileUploadPolicy));
    }

    [Fact]
    public async Task Only_the_open_shift_permission_opens_a_shift()
    {
        Assert.True(await Allowed(AppPermissions.PosOpenShift, AppPermissions.PosOpenShift));
        Assert.False(await Allowed(AppPermissions.PosOpenShift, AppPermissions.PosZReport));
    }

    // ---- what the roles start with ----

    [Fact]
    public void The_open_shift_permission_is_in_the_catalog_and_given_to_admin_manager_and_cashier_only()
    {
        Assert.Contains(RolePermissionSeeder.PermissionCatalog, p => p.Name == AppPermissions.PosOpenShift);

        var holders = RolePermissionSeeder.Permissions.Where(r => r.Value.Contains(AppPermissions.PosOpenShift)).Select(r => r.Key).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { AppRoles.Admin, AppRoles.Cashier, AppRoles.Manager }.OrderBy(x => x).ToArray(), holders);
        Assert.DoesNotContain(AppPermissions.PosOpenShift, RolePermissionSeeder.Permissions[AppRoles.Waiter]);
    }

    [Fact]
    public void Everyone_who_could_close_a_shift_starts_with_the_ability_to_open_one()
    {
        foreach (var (role, permissions) in RolePermissionSeeder.Permissions.Where(r => r.Value.Contains(AppPermissions.PosZReport)))
            Assert.True(permissions.Contains(AppPermissions.PosOpenShift), $"{role} can close a shift but not open one");
    }

    // ---- existing companies keep the ability ----

    private static AppDbContext NewDb() =>
        new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Task Grant(AppDbContext db, params string[] newPermissions)
    {
        var method = typeof(IdentitySeeder).GetMethod("GrantOpenShiftToZReportRolesAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        return (Task)method.Invoke(null, new object[] { db, newPermissions.ToList() })!;
    }

    private static (AppDbContext Db, Permission ZReport, Permission Open) SeedRoles()
    {
        var db = NewDb();
        var zReport = new Permission { Name = AppPermissions.PosZReport, DisplayName = "z", Module = "Pos", Action = "ZReport" };
        var open = new Permission { Name = AppPermissions.PosOpenShift, DisplayName = "o", Module = "Pos", Action = "OpenShift" };
        db.Permissions.AddRange(zReport, open);
        db.Roles.Add(new AppRole("Manager") { Id = 1, CompanyId = 1 });
        db.Roles.Add(new AppRole("Cashier") { Id = 2, CompanyId = 1 });
        db.Roles.Add(new AppRole("Waiter") { Id = 3, CompanyId = 1 });
        db.SaveChanges();
        db.RolePermissions.Add(new RolePermission { RoleId = 1, PermissionId = zReport.Id });
        db.RolePermissions.Add(new RolePermission { RoleId = 2, PermissionId = zReport.Id });
        db.SaveChanges();
        return (db, zReport, open);
    }

    [Fact]
    public async Task When_the_permission_is_new_the_roles_with_the_z_report_get_it_and_the_others_do_not()
    {
        var (db, _, open) = SeedRoles();

        await Grant(db, AppPermissions.PosOpenShift);

        Assert.Equal(new[] { 1, 2 }, db.RolePermissions.Where(x => x.PermissionId == open.Id).Select(x => x.RoleId).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { 1, 2 }, db.RoleClaims.Where(x => x.ClaimType == "Permission" && x.ClaimValue == AppPermissions.PosOpenShift)
            .Select(x => x.RoleId).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task A_later_start_gives_nothing_back_after_an_admin_took_the_permission_away()
    {
        var (db, _, open) = SeedRoles();
        await Grant(db, AppPermissions.PosOpenShift);
        db.RolePermissions.RemoveRange(db.RolePermissions.Where(x => x.RoleId == 2 && x.PermissionId == open.Id));
        db.RoleClaims.RemoveRange(db.RoleClaims.Where(x => x.RoleId == 2));
        db.SaveChanges();

        await Grant(db);   // the permission is no longer new on the next start

        Assert.DoesNotContain(db.RolePermissions, x => x.RoleId == 2 && x.PermissionId == open.Id);
        Assert.Empty(db.RoleClaims.Where(x => x.RoleId == 2));
    }

    [Fact]
    public async Task Granting_twice_does_not_duplicate_anything()
    {
        var (db, _, open) = SeedRoles();

        await Grant(db, AppPermissions.PosOpenShift);
        await Grant(db, AppPermissions.PosOpenShift);

        Assert.Equal(2, db.RolePermissions.Count(x => x.PermissionId == open.Id));
        Assert.Equal(2, db.RoleClaims.Count(x => x.ClaimValue == AppPermissions.PosOpenShift));
    }
}
