using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StorePriceHistoryConfiguration : IEntityTypeConfiguration<StorePriceHistory>
{
    public void Configure(EntityTypeBuilder<StorePriceHistory> b)
    {
        b.ToTable("StorePriceHistories");
        b.HasKey(x => x.Id);
        b.Property(x => x.PriceType).HasConversion<int>();
        b.Property(x => x.OldPrice).HasColumnType("decimal(18,4)");
        b.Property(x => x.NewPrice).HasColumnType("decimal(18,4)");
        b.Property(x => x.Reason).HasMaxLength(300);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.StoreProductId, x.EffectiveFromUtc });
    }
}
