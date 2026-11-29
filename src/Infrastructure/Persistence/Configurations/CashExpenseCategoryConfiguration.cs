using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class CashExpenseCategoryConfiguration : IEntityTypeConfiguration<CashExpenseCategory>
{
    public void Configure(EntityTypeBuilder<CashExpenseCategory> builder)
    {
        builder.ToTable("CashExpenseCategories");
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CompanyId, x.Name }).IsUnique();
    }
}
