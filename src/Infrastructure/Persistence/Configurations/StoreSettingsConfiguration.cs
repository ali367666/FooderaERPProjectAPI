using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> b)
    {
        b.ToTable("StoreSettings");
        b.HasKey(x => x.Id);
        b.Property(x => x.MaxDiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(10m);
        b.Property(x => x.BonusEarnPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        b.Property(x => x.BonusMaxPaymentPercent).HasColumnType("decimal(5,2)").HasDefaultValue(50m);
        b.Property(x => x.ReceiptWidthMm).HasDefaultValue(80);
        b.Property(x => x.QuickSlotCount).HasDefaultValue(50);
        b.Property(x => x.QuickSlotPageSize).HasDefaultValue(50);
        b.Property(x => x.ReceiptHeader).HasMaxLength(200);
        b.Property(x => x.ReceiptFooter).HasMaxLength(200);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.CompanyId).IsUnique();
    }
}
