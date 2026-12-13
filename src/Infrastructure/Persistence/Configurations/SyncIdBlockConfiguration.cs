using Domain.Entities.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class SyncIdBlockConfiguration : IEntityTypeConfiguration<SyncIdBlock>
{
    public void Configure(EntityTypeBuilder<SyncIdBlock> builder)
    {
        builder.Property(x => x.TableName).HasMaxLength(63);
        builder.HasIndex(x => new { x.BranchServerId, x.TableName });
        builder.HasOne(x => x.BranchServer).WithMany().HasForeignKey(x => x.BranchServerId).OnDelete(DeleteBehavior.Cascade);
    }
}
