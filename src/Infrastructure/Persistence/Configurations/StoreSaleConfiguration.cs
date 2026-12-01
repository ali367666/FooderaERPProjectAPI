using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreSaleConfiguration : IEntityTypeConfiguration<StoreSale>
{
    public void Configure(EntityTypeBuilder<StoreSale> b)
    {
        b.ToTable("StoreSales");
        b.HasKey(x => x.Id);
        b.Property(x => x.DocumentNo).IsRequired().HasMaxLength(50);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.FiscalStatus).HasConversion<int>();
        b.Property(x => x.FiscalReceiptNo).HasMaxLength(100);
        b.Property(x => x.FiscalError).HasMaxLength(500);
        b.Property(x => x.SubTotal).HasColumnType("decimal(18,2)");
        b.Property(x => x.DiscountTotal).HasColumnType("decimal(18,2)");
        b.Property(x => x.VatTotal).HasColumnType("decimal(18,2)");
        b.Property(x => x.Total).HasColumnType("decimal(18,2)");
        b.Property(x => x.PaidTotal).HasColumnType("decimal(18,2)");
        b.Property(x => x.ChangeAmount).HasColumnType("decimal(18,2)");
        b.Property(x => x.BonusEarned).HasColumnType("decimal(18,2)");
        b.Property(x => x.BonusSpent).HasColumnType("decimal(18,2)");
        b.Property(x => x.DebtAmount).HasColumnType("decimal(18,2)");
        b.HasOne(x => x.StoreCustomer).WithMany().HasForeignKey(x => x.StoreCustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.CancelReason).HasMaxLength(500);

        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashRegister).WithMany().HasForeignKey(x => x.StoreCashRegisterId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashShift).WithMany().HasForeignKey(x => x.StoreCashShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne(l => l.StoreSale).HasForeignKey(l => l.StoreSaleId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Payments).WithOne(p => p.StoreSale).HasForeignKey(p => p.StoreSaleId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.CompanyId, x.DocumentNo }).IsUnique();
        b.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique();
        b.HasIndex(x => new { x.CompanyId, x.CreatedAtUtc });
    }
}
