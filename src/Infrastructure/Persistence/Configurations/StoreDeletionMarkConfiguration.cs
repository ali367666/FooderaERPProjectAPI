using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class StoreDeletionMarkConfiguration : IEntityTypeConfiguration<StoreDeletionMark>
{
    public void Configure(EntityTypeBuilder<StoreDeletionMark> b)
    {
        b.ToTable("StoreDeletionMarks");
        b.HasKey(x => x.Id);
        b.Property(x => x.ObjectType).HasConversion<int>();
        b.HasIndex(x => new { x.CompanyId, x.ObjectType, x.ObjectId }).IsUnique();
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
