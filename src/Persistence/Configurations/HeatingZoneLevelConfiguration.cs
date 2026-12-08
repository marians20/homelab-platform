using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingZoneLevelConfiguration : IEntityTypeConfiguration<HeatingZoneLevel>
{
    public void Configure(EntityTypeBuilder<HeatingZoneLevel> builder)
    {
        builder.ToTable("heating_zone_levels");
        builder.HasKey(l => new { l.ZoneId, l.Level });
        builder.Property(l => l.Level).HasConversion<string>().HasMaxLength(32);
        builder.Property(l => l.Temperature).HasPrecision(4, 1);
    }
}
