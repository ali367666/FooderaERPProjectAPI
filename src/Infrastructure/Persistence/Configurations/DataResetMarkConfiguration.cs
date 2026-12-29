using Domain.Entities.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

public class DataResetMarkConfiguration : IEntityTypeConfiguration<DataResetMark>
{
    public void Configure(EntityTypeBuilder<DataResetMark> builder)
    {
        builder.ToTable("DataResetMarks");
        builder.HasIndex(x => new { x.CompanyId, x.Id });
    }
}
