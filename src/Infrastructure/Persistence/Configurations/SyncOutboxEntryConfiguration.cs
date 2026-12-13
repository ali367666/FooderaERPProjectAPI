using Domain.Entities.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class SyncOutboxEntryConfiguration : IEntityTypeConfiguration<SyncOutboxEntry>
{
    public void Configure(EntityTypeBuilder<SyncOutboxEntry> builder)
    {
        builder.Property(x => x.TableName).HasMaxLength(63);
        builder.Property(x => x.Operation).HasMaxLength(1);
        builder.HasIndex(x => x.RetryAtUtc);
    }
}
