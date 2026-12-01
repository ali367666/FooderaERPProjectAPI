using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSerialEventConfiguration : IEntityTypeConfiguration<StoreSerialEvent>
{
    public void Configure(EntityTypeBuilder<StoreSerialEvent> b)
    {
        b.ToTable("StoreSerialEvents");
        b.HasKey(x => x.Id);
        b.Property(x => x.Type).HasConversion<int>();
        b.Property(x => x.DocumentType).HasMaxLength(50);
        b.Property(x => x.DocumentNo).HasMaxLength(50);
        b.Property(x => x.Note).HasMaxLength(500);
    }
}
