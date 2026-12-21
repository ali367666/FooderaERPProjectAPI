using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreProductConfiguration : IEntityTypeConfiguration<StoreProduct>
{
    public void Configure(EntityTypeBuilder<StoreProduct> b)
    {
        b.ToTable("StoreProducts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(300);
        b.Property(x => x.Sku).HasMaxLength(100);
        b.Property(x => x.Brand).HasMaxLength(100);
        b.Property(x => x.ImageUrl).HasMaxLength(500);
        b.Property(x => x.Unit).HasConversion<int>();
        b.Property(x => x.PurchasePrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.SalePrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.WholesalePrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.CampaignPrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.VatPercent).HasColumnType("decimal(5,2)");
        b.Property(x => x.AverageCost).HasColumnType("decimal(18,4)");
        b.Property(x => x.MinimumStock).HasColumnType("decimal(18,4)");

        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.CompanyId, x.Name });
        b.HasIndex(x => new { x.CompanyId, x.Sku }).IsUnique().HasFilter("\"Sku\" IS NOT NULL");
    }
}
