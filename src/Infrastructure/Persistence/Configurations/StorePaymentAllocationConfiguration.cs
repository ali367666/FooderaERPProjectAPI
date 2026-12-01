using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StorePaymentAllocationConfiguration : IEntityTypeConfiguration<StorePaymentAllocation>
{
    public void Configure(EntityTypeBuilder<StorePaymentAllocation> b)
    {
        b.ToTable("StorePaymentAllocations");
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.HasOne(x => x.StorePurchase).WithMany().HasForeignKey(x => x.StorePurchaseId).OnDelete(DeleteBehavior.Restrict);
    }
}
