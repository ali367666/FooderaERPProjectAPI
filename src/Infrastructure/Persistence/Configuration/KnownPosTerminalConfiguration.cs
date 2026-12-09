using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations;

public class KnownPosTerminalConfiguration : IEntityTypeConfiguration<KnownPosTerminal>
{
    public void Configure(EntityTypeBuilder<KnownPosTerminal> builder)
    {
        builder.ToTable("KnownPosTerminals");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TerminalId).IsRequired().HasMaxLength(64);
        builder.HasIndex(x => new { x.CompanyId, x.TerminalId }).IsUnique();
    }
}
