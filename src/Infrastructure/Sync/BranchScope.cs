using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Infrastructure.Sync;

/// <summary>
/// Which rows of a restaurant-written table belong to one branch: the table's own branch or warehouse, or else the
/// row it is part of (a line of an order). A table none of these can be said of has no rule and is left out.
/// </summary>
public static class BranchScope
{
    /// <summary>Traces of who did what stay where they were written.</summary>
    private static readonly HashSet<string> Traces = new(StringComparer.Ordinal) { "AuditLogs", "Notifications" };

    public static string? Condition(IEntityType type, int restaurantId) =>
        Condition(type, restaurantId, new HashSet<string>(StringComparer.Ordinal));

    private static string? Condition(IEntityType type, int restaurantId, HashSet<string> visited)
    {
        var table = type.GetTableName();
        if (table is null || Traces.Contains(table) || !SyncTableCatalog.BranchOwned.Contains(table) || !visited.Add(table))
            return null;

        if (type.FindProperty("RestaurantId") is not null)
            return $"\"RestaurantId\" = {restaurantId}";
        if (type.FindProperty("WarehouseId") is not null)
            return $"\"WarehouseId\" IN (SELECT \"Id\" FROM \"Warehouses\" WHERE \"RestaurantId\" = {restaurantId})";

        foreach (var foreignKey in type.GetForeignKeys().OrderByDescending(x => x.IsRequired))
        {
            if (foreignKey.Properties.Count != 1)
                continue;
            var parent = Condition(foreignKey.PrincipalEntityType, restaurantId, visited);
            if (parent is not null)
                return $"\"{foreignKey.Properties[0].Name}\" IN " +
                       $"(SELECT \"Id\" FROM \"{foreignKey.PrincipalEntityType.GetTableName()}\" WHERE {parent})";
        }

        return null;
    }
}
