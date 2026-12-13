using Domain.Entities.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class SyncIdRangeConfiguration : IEntityTypeConfiguration<SyncIdRange>
{
    public void Configure(EntityTypeBuilder<SyncIdRange> builder)
    {
        builder.Property(x => x.TableName).HasMaxLength(63);
        builder.HasIndex(x => new { x.TableName, x.FirstId }).IsUnique();
    }
}
