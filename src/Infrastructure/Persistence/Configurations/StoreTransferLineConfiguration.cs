using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreTransferLineConfiguration : IEntityTypeConfiguration<StoreTransferLine>
{
    public void Configure(EntityTypeBuilder<StoreTransferLine> b)
    {
        b.ToTable("StoreTransferLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.ShippedQuantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.ReceivedQuantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.ShortageQuantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitCost).HasColumnType("decimal(18,4)");
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
