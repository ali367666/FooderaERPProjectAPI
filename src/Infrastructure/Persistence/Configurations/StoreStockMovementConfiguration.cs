using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreStockMovementConfiguration : IEntityTypeConfiguration<StoreStockMovement>
{
    public void Configure(EntityTypeBuilder<StoreStockMovement> b)
    {
        b.ToTable("StoreStockMovements");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<int>();
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.BalanceBefore).HasColumnType("decimal(18,4)");
        b.Property(x => x.BalanceAfter).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitCost).HasColumnType("decimal(18,4)");
        b.Property(x => x.DocumentType).HasMaxLength(50);
        b.Property(x => x.DocumentNo).HasMaxLength(50);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.StoreProductId, x.WarehouseId, x.CreatedAtUtc });
    }
}
