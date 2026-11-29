using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreHeldSaleConfiguration : IEntityTypeConfiguration<StoreHeldSale>
{
    public void Configure(EntityTypeBuilder<StoreHeldSale> b)
    {
        b.ToTable("StoreHeldSales");
        b.HasKey(x => x.Id);
        b.Property(x => x.Title).HasMaxLength(100);
        b.Property(x => x.CartJson).IsRequired();
        b.Property(x => x.Total).HasColumnType("decimal(18,2)");
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashRegister).WithMany().HasForeignKey(x => x.StoreCashRegisterId).OnDelete(DeleteBehavior.Cascade);
    }
}
