using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Infrastructure.Sync;

/// <summary>The names of one table as the database knows them, taken from the EF model.</summary>
public sealed record SyncTable(IEntityType Type, string Name, IReadOnlyList<string> Columns, IReadOnlyList<string> Key)
{
    public static SyncTable Of(AppDbContext context, string name)
    {
        var type = context.Model.GetEntityTypes().First(t => t.BaseType is null && t.GetTableName() == name);
        var store = StoreObjectIdentifier.Table(name, type.GetSchema());

        return new SyncTable(
            type,
            name,
            type.GetProperties().Select(p => p.GetColumnName(store)!).ToList(),
            type.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName(store)!).ToList());
    }

    public static string Quote(IEnumerable<string> names, string prefix = "") =>
        string.Join(", ", names.Select(n => $"{prefix}\"{n}\""));
}
