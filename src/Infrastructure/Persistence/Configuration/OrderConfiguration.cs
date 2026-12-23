using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(x => x.FiscalReceiptNo).HasMaxLength(100);
        builder.Property(x => x.FiscalError).HasMaxLength(500);
        builder.ToTable("Orders");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.Note)
            .HasMaxLength(1000);

        builder.Property(x => x.Status)
            .IsRequired();

        // Paid once: a second payment (or a stale screen writing the old value back) is refused instead of going through.
        builder.Property(x => x.IsPaid)
            .IsConcurrencyToken();

        builder.Property(x => x.OpenedAt)
            .IsRequired();

        builder.Property(x => x.ClosedAt);

        builder.HasOne(x => x.Table)
            .WithMany(x => x.Orders)
            .HasForeignKey(x => x.TableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Waiter)
            .WithMany()
            .HasForeignKey(x => x.WaiterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ProcessedByUser)
            .WithMany()
            .HasForeignKey(x => x.ProcessedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Counterparty)
            .WithMany()
            .HasForeignKey(x => x.CounterpartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.BankCounterparty)
            .WithMany()
            .HasForeignKey(x => x.BankCounterpartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DeliveryDriverEmployee)
            .WithMany()
            .HasForeignKey(x => x.DeliveryDriverEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.DeliveryAddress)
            .HasMaxLength(500);

        builder.Property(x => x.DeliveryPhone)
            .HasMaxLength(50);

        builder.HasMany(x => x.Lines)
       .WithOne(x => x.Order)
       .HasForeignKey(x => x.OrderId)
       .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.CompanyId, x.OrderNumber })
            .IsUnique();

        // Hot paths: the POS list of open orders per branch, and the paid / opened date ranges of the lists, cards and reports.
        builder.HasIndex(x => new { x.CompanyId, x.RestaurantId, x.Status });
        builder.HasIndex(x => new { x.CompanyId, x.PaidAt });
        builder.HasIndex(x => new { x.CompanyId, x.OpenedAt });

        builder.Property(x => x.TotalAmount)
                .HasColumnType("decimal(18,2)")
                .HasDefaultValue(0);

        builder.Property(x => x.PaidAmount)
            .HasColumnType("decimal(18,2)")
            .HasDefaultValue(0);

        builder.Property(x => x.ChangeAmount)
            .HasColumnType("decimal(18,2)")
            .HasDefaultValue(0);

        builder.Property(x => x.ReceiptNumber)
            .HasMaxLength(100);

        builder.Property(x => x.DiscountAmount)
            .HasColumnType("decimal(18,2)")
            .HasDefaultValue(0);

        builder.Property(x => x.ServiceChargeAmount)
            .HasColumnType("decimal(18,2)");

        builder.Property(x => x.ServiceChargePercent)
            .HasColumnType("decimal(5,2)");

        builder.Property(x => x.TableRentalAmount)
            .HasColumnType("decimal(18,2)");
    }
}