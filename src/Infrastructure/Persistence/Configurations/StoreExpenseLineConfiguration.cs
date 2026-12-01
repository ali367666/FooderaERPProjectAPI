using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreExpenseLineConfiguration : IEntityTypeConfiguration<StoreExpenseLine>
{
    public void Configure(EntityTypeBuilder<StoreExpenseLine> b)
    {
        b.ToTable("StoreExpenseLines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
        b.Property(x => x.Payee).HasMaxLength(200);
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasOne(x => x.StoreExpense).WithMany(x => x.Lines).HasForeignKey(x => x.StoreExpenseId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.StoreCashRegister).WithMany().HasForeignKey(x => x.StoreCashRegisterId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreExpenseItem).WithMany().HasForeignKey(x => x.StoreExpenseItemId).OnDelete(DeleteBehavior.Restrict);
    }
}
