using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSaleReturnConfiguration : IEntityTypeConfiguration<StoreSaleReturn>
{
    public void Configure(EntityTypeBuilder<StoreSaleReturn> b)
    {
        b.Property(x => x.FiscalReceiptNo).HasMaxLength(100);
        b.Property(x => x.FiscalError).HasMaxLength(500);
        b.ToTable("StoreSaleReturns");
        b.HasKey(x => x.Id);
        b.Property(x => x.DocumentNo).IsRequired().HasMaxLength(50);
        b.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        b.Property(x => x.TotalAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.RefundAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.DebtCreditAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.BonusRefundAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.BonusClawbackAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.RefundMethod).HasConversion<int>();
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreSale).WithMany().HasForeignKey(x => x.StoreSaleId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashRegister).WithMany().HasForeignKey(x => x.StoreCashRegisterId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashShift).WithMany().HasForeignKey(x => x.StoreCashShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne(l => l.StoreSaleReturn).HasForeignKey(l => l.StoreSaleReturnId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.CompanyId, x.DocumentNo }).IsUnique();
        b.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique();
    }
}
