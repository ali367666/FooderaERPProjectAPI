using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreStockBalanceConfiguration : IEntityTypeConfiguration<StoreStockBalance>
{
    public void Configure(EntityTypeBuilder<StoreStockBalance> b)
    {
        b.ToTable("StoreStockBalances");
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        // PostgreSQL has no rowversion column: the row's own xmin system column plays that part.
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.WarehouseId, x.StoreProductId }).IsUnique();
    }
}
