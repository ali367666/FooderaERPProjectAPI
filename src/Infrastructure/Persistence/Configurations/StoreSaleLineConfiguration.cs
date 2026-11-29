using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSaleLineConfiguration : IEntityTypeConfiguration<StoreSaleLine>
{
    public void Configure(EntityTypeBuilder<StoreSaleLine> b)
    {
        b.ToTable("StoreSaleLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(300);
        b.Property(x => x.Barcode).HasMaxLength(100);
        b.Property(x => x.Sku).HasMaxLength(100);
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.ListPrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.PriceChangeReason).HasMaxLength(300);
        b.Property(x => x.DiscountAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.VatPercent).HasColumnType("decimal(5,2)");
        b.Property(x => x.VatAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.LineTotal).HasColumnType("decimal(18,2)");
        b.Property(x => x.UnitCost).HasColumnType("decimal(18,4)");
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
