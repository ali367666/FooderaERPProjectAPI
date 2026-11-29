using Domain.Entities.WarehouseAndStock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StockPurchaseReturnLineConfiguration : IEntityTypeConfiguration<StockPurchaseReturnLine>
{
    public void Configure(EntityTypeBuilder<StockPurchaseReturnLine> builder)
    {
        builder.ToTable("StockPurchaseReturnLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        builder.Property(x => x.UnitPriceAzn).HasColumnType("decimal(18,4)");

        builder.HasOne(x => x.StockPurchaseLine).WithMany()
            .HasForeignKey(x => x.StockPurchaseLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.StockItem).WithMany()
            .HasForeignKey(x => x.StockItemId).OnDelete(DeleteBehavior.Restrict);
    }
}
