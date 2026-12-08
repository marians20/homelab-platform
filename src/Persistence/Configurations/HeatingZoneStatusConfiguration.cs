using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingZoneStatusConfiguration : IEntityTypeConfiguration<HeatingZoneStatus>
{
    public void Configure(EntityTypeBuilder<HeatingZoneStatus> builder)
    {
        builder.ToTable("heating_zone_status");
        builder.HasKey(s => s.ZoneId);
        builder.Property(s => s.Temperature).HasPrecision(5, 2);
        builder.Property(s => s.TargetTemperature).HasPrecision(4, 1);
        builder.Property(s => s.TargetSource).HasMaxLength(32);
        builder.Property(s => s.Level).HasConversion<string>().HasMaxLength(32);
        builder.HasOne<HeatingZone>().WithOne().HasForeignKey<HeatingZoneStatus>(s => s.ZoneId).OnDelete(DeleteBehavior.Cascade);
    }
}
