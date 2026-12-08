using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Persistence.Entities;

namespace Persistence.Configurations;

internal sealed class HeatingLevelTemperatureConfiguration : IEntityTypeConfiguration<HeatingLevelTemperature>
{
    public void Configure(EntityTypeBuilder<HeatingLevelTemperature> builder)
    {
        builder.ToTable("heating_levels");
        builder.HasKey(l => l.Level);
        builder.Property(l => l.Level).HasConversion<string>().HasMaxLength(32);
        builder.Property(l => l.Temperature).HasPrecision(4, 1);

        builder.HasData(
            new HeatingLevelTemperature { Level = HeatingLevel.Comfort, Temperature = 21m },
            new HeatingLevelTemperature { Level = HeatingLevel.Eco, Temperature = 18m },
            new HeatingLevelTemperature { Level = HeatingLevel.Night, Temperature = 17m },
            new HeatingLevelTemperature { Level = HeatingLevel.Frost, Temperature = 7m });
    }
}
