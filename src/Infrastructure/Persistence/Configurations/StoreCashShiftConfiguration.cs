using Domain.Entities.StoreMode;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class StoreCashShiftConfiguration : IEntityTypeConfiguration<StoreCashShift>
{
    public void Configure(EntityTypeBuilder<StoreCashShift> b)
    {
        b.ToTable("StoreCashShifts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasConversion<int>();
        b.Property(x => x.OpeningCash).HasColumnType("decimal(18,2)");
        b.Property(x => x.ExpectedCash).HasColumnType("decimal(18,2)");
        b.Property(x => x.ActualCash).HasColumnType("decimal(18,2)");
        b.Property(x => x.CashDifference).HasColumnType("decimal(18,2)");
        b.Property(x => x.CloseNote).HasMaxLength(500);
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.StoreCashRegister).WithMany().HasForeignKey(x => x.StoreCashRegisterId).OnDelete(DeleteBehavior.Restrict);

        // One open shift per till.
        b.HasIndex(x => x.StoreCashRegisterId).IsUnique().HasFilter("\"Status\" = 1")
            .HasDatabaseName("IX_StoreCashShifts_OpenPerRegister");
    }
}
