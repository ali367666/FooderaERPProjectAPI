using Domain.Entities.WarehouseAndStock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StockPurchaseReturnConfiguration : IEntityTypeConfiguration<StockPurchaseReturn>
{
    public void Configure(EntityTypeBuilder<StockPurchaseReturn> builder)
    {
        builder.ToTable("StockPurchaseReturns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Note).HasMaxLength(500);

        builder.HasOne(x => x.StockPurchase).WithMany(p => p.Returns)
            .HasForeignKey(x => x.StockPurchaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Company).WithMany()
            .HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines).WithOne(l => l.StockPurchaseReturn)
            .HasForeignKey(l => l.StockPurchaseReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}
