using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSerialUnitConfiguration : IEntityTypeConfiguration<StoreSerialUnit>
{
    public void Configure(EntityTypeBuilder<StoreSerialUnit> b)
    {
        b.ToTable("StoreSerialUnits");
        b.HasKey(x => x.Id);
        b.Property(x => x.SerialNumber).IsRequired().HasMaxLength(100);
        b.Property(x => x.Status).HasConversion<int>();
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreSaleLine).WithMany().HasForeignKey(x => x.StoreSaleLineId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Events).WithOne(e => e.StoreSerialUnit).HasForeignKey(e => e.StoreSerialUnitId).OnDelete(DeleteBehavior.Cascade);

        // A serial / IMEI number exists once per company.
        b.HasIndex(x => new { x.CompanyId, x.SerialNumber }).IsUnique();
        b.HasIndex(x => new { x.StoreProductId, x.WarehouseId, x.Status });
    }
}
