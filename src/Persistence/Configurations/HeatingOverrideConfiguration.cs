using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingOverrideConfiguration : IEntityTypeConfiguration<HeatingOverride>
{
    public void Configure(EntityTypeBuilder<HeatingOverride> builder)
    {
        builder.HasKey(o => o.ZoneId);
        builder.Property(o => o.Kind).HasConversion<string>().HasMaxLength(32);
        builder.Property(o => o.Temperature).HasPrecision(4, 1);
    }
}
