using Domain.Entities.WarehouseAndStock;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StockPurchasePaymentConfiguration : IEntityTypeConfiguration<StockPurchasePayment>
{
    public void Configure(EntityTypeBuilder<StockPurchasePayment> builder)
    {
        builder.ToTable("StockPurchasePayments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        builder.Property(x => x.RemainingAfterAzn).HasColumnType("decimal(18,2)");
        builder.Property(x => x.Note).HasMaxLength(500);

        builder.HasOne(x => x.StockPurchase).WithMany(p => p.Payments)
            .HasForeignKey(x => x.StockPurchaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Company).WithMany()
            .HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
