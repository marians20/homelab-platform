using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Persistence.Entities;

namespace Persistence;

/// <summary>
/// The platform's Postgres database. Tables and columns are snake_case. Also holds the accounts (ASP.NET Core
/// Identity) and the keys that protect the sign-in cookies, so a restart does not sign everyone out.
/// </summary>
public sealed class HomelabDbContext(DbContextOptions<HomelabDbContext> options)
    : IdentityDbContext<User, Role, int>(options), IDataProtectionKeyContext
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

    /// <inheritdoc />
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's own model first; the configurations below rename its tables.
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(HomelabDbContext).Assembly);
    }
}
