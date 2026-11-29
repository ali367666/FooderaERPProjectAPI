using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class QrMenuScanConfiguration : IEntityTypeConfiguration<QrMenuScan>
{
    public void Configure(EntityTypeBuilder<QrMenuScan> builder)
    {
        builder.ToTable("QrMenuScans");
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.RestaurantId, x.ScannedAtUtc });
    }
}
