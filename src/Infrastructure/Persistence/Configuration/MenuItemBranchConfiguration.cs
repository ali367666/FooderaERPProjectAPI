using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class MenuItemBranchConfiguration : IEntityTypeConfiguration<MenuItemBranch>
{
    public void Configure(EntityTypeBuilder<MenuItemBranch> b)
    {
        b.ToTable("MenuItemBranches");
        b.HasKey(x => x.Id);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.MenuItem).WithMany(x => x.Branches).HasForeignKey(x => x.MenuItemId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.MenuItemId, x.RestaurantId }).IsUnique();
    }
}
