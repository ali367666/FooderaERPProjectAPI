using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StorePurchaseReturnConfiguration : IEntityTypeConfiguration<StorePurchaseReturn>
{
    public void Configure(EntityTypeBuilder<StorePurchaseReturn> b)
    {
        b.ToTable("StorePurchaseReturns");
        b.HasKey(x => x.Id);
        b.Property(x => x.DocumentNo).IsRequired().HasMaxLength(50);
        b.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        b.Property(x => x.Total).HasColumnType("decimal(18,2)");
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StorePurchase).WithMany().HasForeignKey(x => x.StorePurchaseId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne(l => l.StorePurchaseReturn).HasForeignKey(l => l.StorePurchaseReturnId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.CompanyId, x.DocumentNo }).IsUnique();
    }
}
