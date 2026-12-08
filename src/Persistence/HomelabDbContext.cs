using Microsoft.EntityFrameworkCore;
using Persistence.Entities;

namespace Persistence;

/// <summary>The platform's Postgres database. Tables and columns are snake_case.</summary>
public sealed class HomelabDbContext(DbContextOptions<HomelabDbContext> options) : DbContext(options)
{
    public DbSet<TemperatureSensor> TemperatureSensors => Set<TemperatureSensor>();

    public DbSet<Actuator> Actuators => Set<Actuator>();

    public DbSet<HeatingLevelTemperature> HeatingLevels => Set<HeatingLevelTemperature>();

    public DbSet<HeatingZone> HeatingZones => Set<HeatingZone>();

    public DbSet<HeatingSwitchPoint> HeatingSwitchPoints => Set<HeatingSwitchPoint>();

    public DbSet<HeatingHoliday> HeatingHolidays => Set<HeatingHoliday>();

    public DbSet<HeatingOverride> HeatingOverrides => Set<HeatingOverride>();

    public DbSet<HeatingSettings> HeatingSettings => Set<HeatingSettings>();

    public DbSet<HeatingStatus> HeatingStatus => Set<HeatingStatus>();

    public DbSet<HeatingZoneStatus> HeatingZoneStatuses => Set<HeatingZoneStatus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HomelabDbContext).Assembly);
}
