using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreLedgerEntryConfiguration : IEntityTypeConfiguration<StoreLedgerEntry>
{
    public void Configure(EntityTypeBuilder<StoreLedgerEntry> b)
    {
        b.ToTable("StoreLedgerEntries");
        b.HasKey(x => x.Id);
        b.Property(x => x.PartyType).HasConversion<int>();
        b.Property(x => x.Type).HasConversion<int>();
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.Property(x => x.DocumentType).HasMaxLength(50);
        b.Property(x => x.DocumentNo).HasMaxLength(50);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CompanyId, x.PartyType, x.PartyId, x.EntryDate });
    }
}
