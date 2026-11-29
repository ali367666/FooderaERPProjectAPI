using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSalePaymentConfiguration : IEntityTypeConfiguration<StoreSalePayment>
{
    public void Configure(EntityTypeBuilder<StoreSalePayment> b)
    {
        b.ToTable("StoreSalePayments");
        b.HasKey(x => x.Id);
        b.Property(x => x.Method).HasConversion<int>();
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.Property(x => x.Reference).HasMaxLength(100);
    }
}
