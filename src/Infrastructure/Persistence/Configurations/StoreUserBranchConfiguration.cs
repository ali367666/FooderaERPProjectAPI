using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreUserBranchConfiguration : IEntityTypeConfiguration<StoreUserBranch>
{
    public void Configure(EntityTypeBuilder<StoreUserBranch> b)
    {
        b.ToTable("StoreUserBranches");
        b.HasKey(x => x.Id);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CompanyId, x.UserId, x.RestaurantId }).IsUnique();
    }
}
