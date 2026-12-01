using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreBonusEntryConfiguration : IEntityTypeConfiguration<StoreBonusEntry>
{
    public void Configure(EntityTypeBuilder<StoreBonusEntry> b)
    {
        b.ToTable("StoreBonusEntries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<int>();
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.Property(x => x.DocumentType).HasMaxLength(50);
        b.Property(x => x.DocumentNo).HasMaxLength(50);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCustomer).WithMany().HasForeignKey(x => x.StoreCustomerId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.StoreCustomerId, x.CreatedAtUtc });
    }
}
