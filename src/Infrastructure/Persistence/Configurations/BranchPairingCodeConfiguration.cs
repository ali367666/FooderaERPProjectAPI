using Domain.Entities.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class BranchPairingCodeConfiguration : IEntityTypeConfiguration<BranchPairingCode>
{
    public void Configure(EntityTypeBuilder<BranchPairingCode> builder)
    {
        builder.Property(x => x.CodeHash).HasMaxLength(64);
        builder.HasIndex(x => x.CodeHash);
        builder.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
    }
}
