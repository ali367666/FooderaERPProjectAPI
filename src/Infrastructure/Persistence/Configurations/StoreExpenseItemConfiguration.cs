using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreExpenseItemConfiguration : IEntityTypeConfiguration<StoreExpenseItem>
{
    public void Configure(EntityTypeBuilder<StoreExpenseItem> b)
    {
        b.ToTable("StoreExpenseItems");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(100);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CompanyId, x.Name }).IsUnique();
    }
}
