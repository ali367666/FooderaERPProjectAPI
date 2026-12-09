using System.Text.RegularExpressions;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Tests.Postgres;

/// <summary>
/// The real model on PostgreSQL. The model still carries a few SQL Server details (nvarchar columns, [bracketed] index filters, rowversion);
/// they are translated here so the schema can be created on Postgres. When the project itself moves to Postgres this class goes away.
/// </summary>
public sealed class PostgresAppDbContext : AppDbContext
{
    public PostgresAppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                var type = property.GetColumnType();
                if (type is not null && (type.Contains("nvarchar", StringComparison.OrdinalIgnoreCase)
                    || type.Contains("datetime2", StringComparison.OrdinalIgnoreCase)
                    || type.Contains("varbinary", StringComparison.OrdinalIgnoreCase)))
                    property.SetColumnType(type.Contains("nvarchar(max)", StringComparison.OrdinalIgnoreCase) ? "text" : null);

                if (property.IsConcurrencyToken && property.ClrType == typeof(byte[]))
                {
                    property.IsConcurrencyToken = false;
                    property.ValueGenerated = ValueGenerated.Never;
                    property.IsNullable = true;
                }
            }

            foreach (var index in entity.GetIndexes())
            {
                if (index.GetFilter() is not { } filter) continue;
                var fixedFilter = Regex.Replace(filter, @"\[(\w+)\]", "\"$1\"");
                fixedFilter = Regex.Replace(fixedFilter, @"(""IsOpening""\s*=\s*)1", "$1true");
                index.SetFilter(fixedFilter);
            }
        }
    }
}
