using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class MenuItemVariantConfiguration : IEntityTypeConfiguration<MenuItemVariant>
{
    public void Configure(EntityTypeBuilder<MenuItemVariant> b)
    {
        b.ToTable("MenuItemVariants");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(100);
        b.Property(x => x.Price).HasColumnType("decimal(18,2)");
        b.Property(x => x.Factor).HasColumnType("decimal(18,4)").HasDefaultValue(1m);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.MenuItem).WithMany(x => x.Variants).HasForeignKey(x => x.MenuItemId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.MenuItemId);
    }
}
