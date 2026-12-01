using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreProductBarcodeConfiguration : IEntityTypeConfiguration<StoreProductBarcode>
{
    public void Configure(EntityTypeBuilder<StoreProductBarcode> b)
    {
        b.ToTable("StoreProductBarcodes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Barcode).IsRequired().HasMaxLength(100);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreProduct).WithMany(p => p.Barcodes)
            .HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.CompanyId, x.Barcode }).IsUnique();
    }
}
