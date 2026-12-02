using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class PlatformContactConfiguration : IEntityTypeConfiguration<PlatformContact>
{
    public void Configure(EntityTypeBuilder<PlatformContact> b)
    {
        b.ToTable("PlatformContacts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).IsRequired().HasMaxLength(150);
        b.Property(x => x.LogoUrl).HasMaxLength(500);
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.SecondPhone).HasMaxLength(30);
        b.Property(x => x.WhatsApp).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.Website).HasMaxLength(300);
        b.Property(x => x.Address).HasMaxLength(300);
        b.Property(x => x.WorkHours).HasMaxLength(150);
    }
}
