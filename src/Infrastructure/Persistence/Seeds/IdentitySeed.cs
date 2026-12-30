using System.Security.Claims;
using System.Reflection;
using Domain.Constants;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Identity;

public static class IdentitySeeder
{
    public static async Task SeedRolesAndPermissionsAsync(
        RoleManager<AppRole> roleManager,
        AppDbContext dbContext)
    {
        await NormalizePermissionNamesAsync(dbContext);
        await RepairGlobalRolesAsync(dbContext);

        var permissionConstants = typeof(AppPermissions)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(x => x.IsLiteral && !x.IsInitOnly && x.FieldType == typeof(string))
            .Select(x => (string)x.GetRawConstantValue()!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var newPermissionNames = new List<string>();
        foreach (var permissionName in permissionConstants)
        {
            var permission = await dbContext.Permissions.FirstOrDefaultAsync(x => x.Name == permissionName);
            if (permission is null)
            {
                newPermissionNames.Add(permissionName);
                var (module, action) = ParseModuleAction(permissionName);
                dbContext.Permissions.Add(new Permission
                {
                    Name = permissionName,
                    DisplayName = permissionName == AppPermissions.ReceiptPrint ? "Qəbzi çap et" : BuildDisplayName(module, action),
                    Module = module,
                    Action = action
                });
            }
        }
        await dbContext.SaveChangesAsync();

        // Default permission sets below are applied ONLY the first time a role is created.
        // Once a role exists, its permissions are owned entirely by the /dashboard/role-permissions
        // UI (UpdateRolePermissionsAsync) — re-applying the hardcoded list on every startup would
        // silently undo any permission an admin revoked through that screen.
        //
        // These are GLOBAL template roles (CompanyId = null) — they are never assigned to a user
        // directly. Every new company gets its own copy, cloned from these templates, so each
        // tenant's "Admin"/"Waiter"/etc. permissions can diverge without affecting other tenants.
        var roles = RolePermissionSeeder.Permissions.Keys.ToArray();

        foreach (var roleName in roles)
        {
            var role = await roleManager.Roles.FirstOrDefaultAsync(r => r.NormalizedName == roleName.ToUpperInvariant() && r.CompanyId == null);
            var isNewRole = role is null;

            if (role is null)
            {
                role = new AppRole(roleName) { NormalizedName = roleName.ToUpperInvariant(), CompanyId = null };
                dbContext.Roles.Add(role);
                await dbContext.SaveChangesAsync();
            }

            if (!isNewRole)
                continue;

            if (RolePermissionSeeder.Permissions.TryGetValue(roleName, out var permissions))
            {
                var permissionRows = await dbContext.Permissions
                    .Where(x => permissions.Contains(x.Name))
                    .ToListAsync();

                foreach (var row in permissionRows)
                {
                    dbContext.RolePermissions.Add(new RolePermission
                    {
                        RoleId = role.Id,
                        PermissionId = row.Id
                    });
                }

                foreach (var permission in permissions)
                {
                    await roleManager.AddClaimAsync(
                        role,
                        new Claim("Permission", permission));
                }
            }
        }

        await GrantLowerPriceToChangePriceRolesAsync(dbContext, newPermissionNames);
        await GrantOpenShiftToZReportRolesAsync(dbContext, newPermissionNames);
        await GrantReceiptPrintToReceiptViewRolesAsync(roleManager, dbContext, newPermissionNames);
        await GrantReceiptPermissionsToCompanyAdminsOnceAsync(roleManager, dbContext);
        await GrantNewDeletionPermissionsToCompanyAdminsAsync(roleManager, dbContext, newPermissionNames);
        await EnsureSuperAdminHasAllPermissionsAsync(roleManager, dbContext);
        await EnsureAdminTemplateHasBroadPermissionsAsync(roleManager, dbContext);
        await EnsureCompanySuperAdminTemplateAsync(roleManager, dbContext, newPermissionNames);

        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Looking at old receipts and correcting them is up to each company's admin. An admin can only hand out what their own role holds,
    /// so the first time these permissions exist (no role of any company holds them yet) every company Admin / CompanySuperAdmin role gets
    /// them; after that the admin decides who has them and a later start never gives them back.
    /// </summary>
    private static async Task GrantReceiptPermissionsToCompanyAdminsOnceAsync(RoleManager<AppRole> roleManager, AppDbContext dbContext)
    {
        var names = new[]
        {
            AppPermissions.ReceiptView, AppPermissions.ReceiptPrint, AppPermissions.ReceiptEditPayment, AppPermissions.ReceiptEditItems
        };
        var superAdmin = AppRoles.SuperAdmin.ToUpperInvariant();
        var companyAdminNames = new[] { AppRoles.Admin.ToUpperInvariant(), AppRoles.CompanySuperAdmin.ToUpperInvariant() };

        var adminRoles = await dbContext.Roles
            .Where(r => r.CompanyId != null && r.NormalizedName != null && companyAdminNames.Contains(r.NormalizedName))
            .ToListAsync();
        if (adminRoles.Count == 0)
            return;

        foreach (var name in names)
        {
            var permission = await dbContext.Permissions.AsNoTracking().FirstOrDefaultAsync(x => x.Name == name);
            if (permission is null)
                continue;

            var heldByACompanyRole = await dbContext.RolePermissions.AnyAsync(x =>
                x.PermissionId == permission.Id && x.Role.NormalizedName != superAdmin);
            if (heldByACompanyRole)
                continue;

            foreach (var role in adminRoles)
                await GrantRolePermissionsAsync(roleManager, dbContext, role, new List<Permission> { permission });
        }
    }

    /// <summary>
    /// Bulk processing and data reset delete data, so company Admin / CompanySuperAdmin roles get them only on the start that creates
    /// them: once taken away they never come back by themselves.
    /// </summary>
    private static async Task GrantNewDeletionPermissionsToCompanyAdminsAsync(
        RoleManager<AppRole> roleManager, AppDbContext dbContext, List<string> newPermissionNames)
    {
        var names = new[] { AppPermissions.StoreBulkView, AppPermissions.StoreBulkDelete, AppPermissions.CompanyDataReset, AppPermissions.StoreCorrectionEdit }
            .Where(newPermissionNames.Contains)
            .ToList();
        if (names.Count == 0)
            return;

        var companyAdminNames = new[] { AppRoles.Admin.ToUpperInvariant(), AppRoles.CompanySuperAdmin.ToUpperInvariant() };
        var adminRoles = await dbContext.Roles
            .Where(r => r.CompanyId != null && r.NormalizedName != null && companyAdminNames.Contains(r.NormalizedName))
            .ToListAsync();
        var permissions = await dbContext.Permissions.AsNoTracking().Where(x => names.Contains(x.Name)).ToListAsync();

        foreach (var role in adminRoles)
            await GrantRolePermissionsAsync(roleManager, dbContext, role, permissions);
    }

    /// <summary>
    /// Printing a receipt used to come with seeing it. When Receipt.Print first appears, every role that already holds Receipt.View gets it,
    /// so nobody loses printing; after that it is given and taken away on its own.
    /// </summary>
    private static async Task GrantReceiptPrintToReceiptViewRolesAsync(
        RoleManager<AppRole> roleManager, AppDbContext dbContext, List<string> newPermissionNames)
    {
        if (!newPermissionNames.Contains(AppPermissions.ReceiptPrint))
            return;

        var print = await dbContext.Permissions.AsNoTracking().FirstAsync(x => x.Name == AppPermissions.ReceiptPrint);
        var roles = await dbContext.Roles
            .Where(r => dbContext.RolePermissions.Any(x => x.RoleId == r.Id && x.Permission.Name == AppPermissions.ReceiptView))
            .ToListAsync();

        foreach (var role in roles)
            await GrantRolePermissionsAsync(roleManager, dbContext, role, new List<Permission> { print });
    }

    /// <summary>
    /// Pos.ChangePrice used to let a role set any price. When Pos.LowerPrice first appears, every role
    /// that already holds Pos.ChangePrice gets it too, so nobody loses the ability to lower prices.
    /// </summary>
    /// <summary>
    /// Opening a shift used to be open to everyone signed in. The first time the permission exists, the roles that may close a shift
    /// (Pos.ZReport) get it, so nobody loses the ability; afterwards the admin hands it out on the role-permissions screen.
    /// </summary>
    private static async Task GrantOpenShiftToZReportRolesAsync(AppDbContext dbContext, List<string> newPermissionNames)
    {
        if (!newPermissionNames.Contains(AppPermissions.PosOpenShift))
            return;

        var open = await dbContext.Permissions.FirstAsync(x => x.Name == AppPermissions.PosOpenShift);
        var roleIds = await dbContext.RolePermissions
            .Where(x => x.Permission.Name == AppPermissions.PosZReport)
            .Select(x => x.RoleId)
            .Distinct()
            .ToListAsync();

        foreach (var roleId in roleIds)
        {
            if (!await dbContext.RolePermissions.AnyAsync(x => x.RoleId == roleId && x.PermissionId == open.Id))
                dbContext.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = open.Id });

            if (!await dbContext.RoleClaims.AnyAsync(x => x.RoleId == roleId && x.ClaimType == "Permission" && x.ClaimValue == open.Name))
                dbContext.RoleClaims.Add(new IdentityRoleClaim<int> { RoleId = roleId, ClaimType = "Permission", ClaimValue = open.Name });
        }

        await dbContext.SaveChangesAsync();
    }

    private static async Task GrantLowerPriceToChangePriceRolesAsync(AppDbContext dbContext, List<string> newPermissionNames)
    {
        if (!newPermissionNames.Contains(AppPermissions.PosLowerPrice))
            return;

        var lower = await dbContext.Permissions.FirstAsync(x => x.Name == AppPermissions.PosLowerPrice);
        var roleIds = await dbContext.RolePermissions
            .Where(x => x.Permission.Name == AppPermissions.PosChangePrice)
            .Select(x => x.RoleId)
            .Distinct()
            .ToListAsync();

        foreach (var roleId in roleIds)
        {
            if (!await dbContext.RolePermissions.AnyAsync(x => x.RoleId == roleId && x.PermissionId == lower.Id))
                dbContext.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = lower.Id });

            if (!await dbContext.RoleClaims.AnyAsync(x => x.RoleId == roleId && x.ClaimType == "Permission" && x.ClaimValue == lower.Name))
                dbContext.RoleClaims.Add(new IdentityRoleClaim<int> { RoleId = roleId, ClaimType = "Permission", ClaimValue = lower.Name });
        }

        await dbContext.SaveChangesAsync();
    }

    /// <summary>Permissions reserved for the platform SuperAdmin — never assignable to a tenant's own roles.</summary>
    internal static readonly string[] PlatformOnlyPermissions =
    [
        Domain.Constants.AppPermissions.CompanyView,
        Domain.Constants.AppPermissions.CompanyCreate,
        Domain.Constants.AppPermissions.CompanyUpdate,
        Domain.Constants.AppPermissions.CompanyDelete,
    ];

    /// <summary>
    /// Global roles used to be inserted without a NormalizedName, so every lookup by name missed
    /// them: each startup added another copy, UserManager.AddToRoleAsync threw "Role ... does not
    /// exist", the SuperAdmin user was left without its role, and new companies got no Admin role
    /// cloned. Fills the missing names in and merges the duplicates into the oldest copy.
    /// </summary>
    private static async Task RepairGlobalRolesAsync(AppDbContext dbContext)
    {
        var globalRoles = await dbContext.Roles.Where(r => r.CompanyId == null).ToListAsync();
        foreach (var role in globalRoles.Where(r => r.NormalizedName == null && r.Name != null))
            role.NormalizedName = role.Name!.ToUpperInvariant();
        await dbContext.SaveChangesAsync();

        foreach (var group in globalRoles.Where(r => r.NormalizedName != null).GroupBy(r => r.NormalizedName))
        {
            var keeper = group.OrderBy(r => r.Id).First();
            var duplicateIds = group.Where(r => r.Id != keeper.Id).Select(r => r.Id).ToList();
            if (duplicateIds.Count == 0)
                continue;

            var keeperUserIds = await dbContext.UserRoles.Where(x => x.RoleId == keeper.Id).Select(x => x.UserId).ToListAsync();
            var keeperPermissionIds = await dbContext.RolePermissions.Where(x => x.RoleId == keeper.Id).Select(x => x.PermissionId).ToListAsync();
            var keeperClaimValues = await dbContext.RoleClaims.Where(x => x.RoleId == keeper.Id).Select(x => x.ClaimType + "|" + x.ClaimValue).ToListAsync();

            var userRoles = await dbContext.UserRoles.Where(x => duplicateIds.Contains(x.RoleId)).ToListAsync();
            foreach (var userId in userRoles.Select(x => x.UserId).Distinct().Except(keeperUserIds))
                dbContext.UserRoles.Add(new IdentityUserRole<int> { UserId = userId, RoleId = keeper.Id });
            dbContext.UserRoles.RemoveRange(userRoles);

            var rolePermissions = await dbContext.RolePermissions.Where(x => duplicateIds.Contains(x.RoleId)).ToListAsync();
            foreach (var permissionId in rolePermissions.Select(x => x.PermissionId).Distinct().Except(keeperPermissionIds))
                dbContext.RolePermissions.Add(new RolePermission { RoleId = keeper.Id, PermissionId = permissionId });
            dbContext.RolePermissions.RemoveRange(rolePermissions);

            var roleClaims = await dbContext.RoleClaims.Where(x => duplicateIds.Contains(x.RoleId)).ToListAsync();
            foreach (var claim in roleClaims.GroupBy(x => x.ClaimType + "|" + x.ClaimValue).Where(g => !keeperClaimValues.Contains(g.Key)))
                dbContext.RoleClaims.Add(new IdentityRoleClaim<int> { RoleId = keeper.Id, ClaimType = claim.First().ClaimType, ClaimValue = claim.First().ClaimValue });
            dbContext.RoleClaims.RemoveRange(roleClaims);

            dbContext.Roles.RemoveRange(group.Where(r => r.Id != keeper.Id));
            await dbContext.SaveChangesAsync();
        }
    }

    private static async Task NormalizePermissionNamesAsync(AppDbContext dbContext)
    {
        await NormalizePermissionAliasAsync(
            dbContext,
            oldName: "AuditLog.View",
            newName: "Permissions.AuditLog.View");
        await NormalizePermissionAliasAsync(
            dbContext,
            oldName: "AuditLogs.View",
            newName: "Permissions.AuditLog.View");

        await dbContext.SaveChangesAsync();
    }

    private static async Task NormalizePermissionAliasAsync(
        AppDbContext dbContext,
        string oldName,
        string newName)
    {
        if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
            return;

        var oldPermission = await dbContext.Permissions.FirstOrDefaultAsync(x => x.Name == oldName);
        if (oldPermission is null)
            return;

        var targetPermission = await dbContext.Permissions.FirstOrDefaultAsync(x => x.Name == newName);
        if (targetPermission is null)
        {
            oldPermission.Name = newName;
            var (module, action) = ParseModuleAction(newName);
            oldPermission.Module = module;
            oldPermission.Action = action;
            oldPermission.DisplayName = BuildDisplayName(module, action);
        }
        else
        {
            var oldRoleMappings = await dbContext.RolePermissions
                .Where(x => x.PermissionId == oldPermission.Id)
                .ToListAsync();
            foreach (var rolePermission in oldRoleMappings)
            {
                var exists = await dbContext.RolePermissions.AnyAsync(x =>
                    x.RoleId == rolePermission.RoleId && x.PermissionId == targetPermission.Id);
                if (!exists)
                    rolePermission.PermissionId = targetPermission.Id;
                else
                    dbContext.RolePermissions.Remove(rolePermission);
            }

            dbContext.Permissions.Remove(oldPermission);
        }

        var roleClaims = await dbContext.RoleClaims
            .Where(x => x.ClaimType == "Permission" && x.ClaimValue == oldName)
            .ToListAsync();
        foreach (var claim in roleClaims)
            claim.ClaimValue = newName;

        var userClaims = await dbContext.UserClaims
            .Where(x => x.ClaimType == "Permission" && x.ClaimValue == oldName)
            .ToListAsync();
        foreach (var claim in userClaims)
            claim.ClaimValue = newName;
    }

    private static (string Module, string Action) ParseModuleAction(string permissionName)
    {
        var normalized = permissionName.StartsWith("Permissions.", StringComparison.OrdinalIgnoreCase)
            ? permissionName["Permissions.".Length..]
            : permissionName;

        var parts = normalized.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return (parts[^2], parts[^1]);

        if (parts.Length == 1)
            return (parts[0], "Access");

        return ("General", "Access");
    }

    private static string BuildDisplayName(string module, string action)
    {
        var moduleLabel = SplitCamelCase(module);
        var actionLabel = SplitCamelCase(action);
        return $"{actionLabel} {moduleLabel}";
    }

    private static string SplitCamelCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        return string.Concat(value.Select((c, i) =>
            i > 0 && char.IsUpper(c) && !char.IsUpper(value[i - 1]) ? $" {c}" : c.ToString()));
    }

    /// <summary>The platform SuperAdmin (global, CompanyId = null) always has every permission.</summary>
    private static async Task EnsureSuperAdminHasAllPermissionsAsync(
        RoleManager<AppRole> roleManager,
        AppDbContext dbContext)
    {
        var superAdminRole = await roleManager.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == AppRoles.SuperAdmin.ToUpperInvariant() && r.CompanyId == null);
        if (superAdminRole is null)
        {
            superAdminRole = new AppRole(AppRoles.SuperAdmin) { NormalizedName = AppRoles.SuperAdmin.ToUpperInvariant(), CompanyId = null };
            dbContext.Roles.Add(superAdminRole);
            await dbContext.SaveChangesAsync();
        }

        var allPermissions = await dbContext.Permissions.AsNoTracking().ToListAsync();
        await GrantRolePermissionsAsync(roleManager, dbContext, superAdminRole, allPermissions);
    }

    /// <summary>
    /// The global "Admin" TEMPLATE (CompanyId = null, cloned for each new company) gets every
    /// permission except the platform-only ones — a tenant's own Admin can run their whole
    /// business but can never see or manage other companies.
    /// </summary>
    private static async Task EnsureAdminTemplateHasBroadPermissionsAsync(
        RoleManager<AppRole> roleManager,
        AppDbContext dbContext)
    {
        var adminTemplateRole = await roleManager.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == AppRoles.Admin.ToUpperInvariant() && r.CompanyId == null);
        if (adminTemplateRole is null)
        {
            adminTemplateRole = new AppRole(AppRoles.Admin) { NormalizedName = AppRoles.Admin.ToUpperInvariant(), CompanyId = null };
            dbContext.Roles.Add(adminTemplateRole);
            await dbContext.SaveChangesAsync();
        }

        var tenantPermissions = await dbContext.Permissions
            .AsNoTracking()
            .Where(x => !PlatformOnlyPermissions.Contains(x.Name))
            .ToListAsync();
        await GrantRolePermissionsAsync(roleManager, dbContext, adminTemplateRole, tenantPermissions);
    }

    /// <summary>
    /// The shared "CompanySuperAdmin" template (CompanyId = null). Its permissions are the ceiling
    /// for every company and are owned by the platform SuperAdmin from the Roles screen, so they're
    /// NOT re-granted on every startup — only when the role is first created (every tenant
    /// permission) and when a brand-new permission appears in code (so new features aren't
    /// silently unavailable to all companies until someone ticks them).
    /// </summary>
    private static async Task EnsureCompanySuperAdminTemplateAsync(
        RoleManager<AppRole> roleManager,
        AppDbContext dbContext,
        List<string> newPermissionNames)
    {
        var normalized = AppRoles.CompanySuperAdmin.ToUpperInvariant();
        var role = await roleManager.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == normalized && r.CompanyId == null);

        List<Permission> toGrant;
        if (role is null)
        {
            role = new AppRole(AppRoles.CompanySuperAdmin) { NormalizedName = normalized, CompanyId = null };
            dbContext.Roles.Add(role);
            await dbContext.SaveChangesAsync();

            toGrant = await dbContext.Permissions.AsNoTracking()
                .Where(x => !PlatformOnlyPermissions.Contains(x.Name))
                .ToListAsync();
        }
        else
        {
            if (newPermissionNames.Count == 0)
                return;
            toGrant = await dbContext.Permissions.AsNoTracking()
                .Where(x => newPermissionNames.Contains(x.Name) && !PlatformOnlyPermissions.Contains(x.Name))
                .ToListAsync();
        }

        await GrantRolePermissionsAsync(roleManager, dbContext, role, toGrant);
    }

    private static async Task GrantRolePermissionsAsync(
        RoleManager<AppRole> roleManager,
        AppDbContext dbContext,
        AppRole role,
        List<Permission> permissions)
    {
        var existingPermissionIdsFromDb = await dbContext.RolePermissions
            .Where(x => x.RoleId == role.Id)
            .Select(x => x.PermissionId)
            .ToListAsync();
        var existingPermissionIdsTracked = dbContext.ChangeTracker.Entries<RolePermission>()
            .Where(x => x.Entity.RoleId == role.Id && x.State != EntityState.Deleted)
            .Select(x => x.Entity.PermissionId)
            .ToList();
        var existingPermissionIds = existingPermissionIdsFromDb
            .Concat(existingPermissionIdsTracked)
            .Distinct()
            .ToHashSet();

        foreach (var permission in permissions.Where(x => !existingPermissionIds.Contains(x.Id)))
        {
            dbContext.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permission.Id
            });
        }
        await dbContext.SaveChangesAsync();

        // Written directly to AspNetRoleClaims — RoleManager.AddClaimAsync re-validates the role's
        // name on every single call, which now legitimately fails (multiple companies share role
        // names) and silently drops the claim instead of persisting it.
        var existingValues = await dbContext.RoleClaims
            .Where(x => x.RoleId == role.Id && x.ClaimType == "Permission")
            .Select(x => x.ClaimValue!)
            .ToListAsync();
        var existingValueSet = existingValues.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var permission in permissions.Where(x => !existingValueSet.Contains(x.Name)))
        {
            dbContext.RoleClaims.Add(new IdentityRoleClaim<int>
            {
                RoleId = role.Id,
                ClaimType = "Permission",
                ClaimValue = permission.Name
            });
        }
        await dbContext.SaveChangesAsync();
    }
}