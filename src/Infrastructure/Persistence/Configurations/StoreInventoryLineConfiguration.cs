using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreInventoryLineConfiguration : IEntityTypeConfiguration<StoreInventoryLine>
{
    public void Configure(EntityTypeBuilder<StoreInventoryLine> b)
    {
        b.ToTable("StoreInventoryLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ExpectedQuantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.CountedQuantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.Difference).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitCost).HasColumnType("decimal(18,4)");
        b.Property(x => x.Reason).HasMaxLength(300);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
