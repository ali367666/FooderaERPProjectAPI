using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreQuickSlotConfiguration : IEntityTypeConfiguration<StoreQuickSlot>
{
    public void Configure(EntityTypeBuilder<StoreQuickSlot> b)
    {
        b.ToTable("StoreQuickSlots");
        b.HasKey(x => x.Id);
        b.Property(x => x.Label).HasMaxLength(60);
        b.Property(x => x.Color).HasMaxLength(20);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashRegister).WithMany().HasForeignKey(x => x.StoreCashRegisterId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.StoreProduct).WithMany().HasForeignKey(x => x.StoreProductId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.StoreCashRegisterId, x.SlotNumber }).IsUnique();
    }
}
