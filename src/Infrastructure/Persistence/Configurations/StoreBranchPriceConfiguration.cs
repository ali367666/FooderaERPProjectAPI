using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreBranchPriceConfiguration : IEntityTypeConfiguration<StoreBranchPrice>
{
    public void Configure(EntityTypeBuilder<StoreBranchPrice> b)
    {
        b.ToTable("StoreBranchPrices");
        b.HasKey(x => x.Id);
        b.Property(x => x.SalePrice).HasColumnType("decimal(18,2)");
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CompanyId, x.RestaurantId, x.StoreProductId }).IsUnique();
    }
}
