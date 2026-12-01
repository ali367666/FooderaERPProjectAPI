using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StorePurchaseReturnLineConfiguration : IEntityTypeConfiguration<StorePurchaseReturnLine>
{
    public void Configure(EntityTypeBuilder<StorePurchaseReturnLine> b)
    {
        b.ToTable("StorePurchaseReturnLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(300);
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitAmount).HasColumnType("decimal(18,4)");
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.HasOne(x => x.StorePurchaseLine).WithMany().HasForeignKey(x => x.StorePurchaseLineId).OnDelete(DeleteBehavior.Restrict);
    }
}
