using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSaleReturnLineConfiguration : IEntityTypeConfiguration<StoreSaleReturnLine>
{
    public void Configure(EntityTypeBuilder<StoreSaleReturnLine> b)
    {
        b.ToTable("StoreSaleReturnLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(300);
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitAmount).HasColumnType("decimal(18,4)");
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.Property(x => x.UnitCost).HasColumnType("decimal(18,4)");
        b.Property(x => x.Condition).HasConversion<int>();
        b.HasOne(x => x.StoreSaleLine).WithMany().HasForeignKey(x => x.StoreSaleLineId).OnDelete(DeleteBehavior.Restrict);
    }
}
