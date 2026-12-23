using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingZoneConfiguration : IEntityTypeConfiguration<HeatingZone>
{
    public void Configure(EntityTypeBuilder<HeatingZone> builder)
    {
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Name).HasMaxLength(64);
        builder.Property(z => z.MinimumTemperature).HasPrecision(4, 1);
        builder.HasIndex(z => z.Name).IsUnique();

        builder.HasMany(z => z.Sensors)
            .WithMany()
            .UsingEntity(
                "heating_zone_sensors",
                r => r.HasOne(typeof(TemperatureSensor)).WithMany().HasForeignKey("sensor_id").OnDelete(DeleteBehavior.Cascade),
                l => l.HasOne(typeof(HeatingZone)).WithMany().HasForeignKey("zone_id").OnDelete(DeleteBehavior.Cascade));

        builder.HasMany(z => z.Valves)
            .WithMany()
            .UsingEntity(
                "heating_zone_valves",
                r => r.HasOne(typeof(Actuator)).WithMany().HasForeignKey("actuator_id").OnDelete(DeleteBehavior.Cascade),
                l => l.HasOne(typeof(HeatingZone)).WithMany().HasForeignKey("zone_id").OnDelete(DeleteBehavior.Cascade));

        builder.HasMany(z => z.LevelTemperatures).WithOne().HasForeignKey(l => l.ZoneId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(z => z.SwitchPoints).WithOne().HasForeignKey(p => p.ZoneId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(z => z.Override).WithOne().HasForeignKey<HeatingOverride>(o => o.ZoneId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany<HeatingHoliday>().WithOne().HasForeignKey(h => h.ZoneId).OnDelete(DeleteBehavior.Cascade);
    }
}
