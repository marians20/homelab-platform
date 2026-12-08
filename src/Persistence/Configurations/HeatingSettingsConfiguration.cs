using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingSettingsConfiguration : IEntityTypeConfiguration<HeatingSettings>
{
    public void Configure(EntityTypeBuilder<HeatingSettings> builder)
    {
        builder.ToTable("heating_settings", t => t.HasCheckConstraint("ck_heating_settings_single_row", "id = 1"));
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.BoilerActuatorId).HasMaxLength(255);
        builder.Property(s => s.TimeZone).HasMaxLength(64);
        builder.Property(s => s.FrostFloor).HasPrecision(4, 1);
        builder.Property(s => s.TurnOnBelow).HasPrecision(3, 1);
        builder.Property(s => s.TurnOffAbove).HasPrecision(3, 1);
        builder.Property(s => s.GuardMargin).HasPrecision(3, 1);
        builder.Property(s => s.LeadCeiling).HasPrecision(3, 1);

        // Off until someone turns it on: a deploy never starts driving the boiler by itself.
        builder.HasData(new HeatingSettings
        {
            Id = HeatingSettings.SingletonId,
            Enabled = false,
            TimeZone = "Europe/Bucharest",
            FrostFloor = 5m,
            TurnOnBelow = 0.3m,
            TurnOffAbove = 0.2m,
            MinimumOnMinutes = 5,
            MinimumOffMinutes = 5,
            GuardMargin = 0.5m,
            LeadCeiling = 1.5m,
            MaximumRunMinutes = 240,
            StaleAfterMinutes = 240,
        });
    }
}
