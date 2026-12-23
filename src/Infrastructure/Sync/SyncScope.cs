using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Infrastructure.Sync;

/// <summary>
/// Which rows of a table belong to one company — the same condition in the cloud (what is sent) and in the restaurant
/// (what may be replaced). A table without a known rule is refused rather than sent whole.
/// </summary>
public static class SyncScope
{
    public static string Condition(IEntityType type, int companyId)
    {
        var users = $"SELECT \"Id\" FROM \"AspNetUsers\" WHERE \"CompanyId\" = {companyId}";
        var roles = $"SELECT \"Id\" FROM \"AspNetRoles\" WHERE \"CompanyId\" = {companyId} OR \"CompanyId\" IS NULL";

        return type.GetTableName() switch
        {
            "Companies" => $"\"Id\" = {companyId}",
            // The permission list and the template roles are the same for every company.
            "Permissions" or "PlatformContacts" => "TRUE",
            "AspNetRoles" => $"\"CompanyId\" = {companyId} OR \"CompanyId\" IS NULL",
            "AspNetRoleClaims" or "RolePermissions" => $"\"RoleId\" IN ({roles})",
            "AspNetUserClaims" or "AspNetUserLogins" or "AspNetUserRoles" or "UserPermissions" => $"\"UserId\" IN ({users})",
            "RestaurantSettings" => $"\"RestaurantId\" IN (SELECT \"Id\" FROM \"Restaurants\" WHERE \"CompanyId\" = {companyId})",
            "MenuItemSetComponents" => $"\"SetMenuItemId\" IN (SELECT \"Id\" FROM \"MenuItems\" WHERE \"CompanyId\" = {companyId})",
            var table when type.FindProperty("CompanyId") is not null => $"\"CompanyId\" = {companyId}",
            var table => throw new InvalidOperationException($"No company rule for the table {table}.")
        };
    }
}
