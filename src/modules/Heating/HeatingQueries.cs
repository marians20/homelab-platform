using Microsoft.EntityFrameworkCore;
using Persistence;
using Persistence.Entities;

namespace Heating;

/// <summary>Reads and checks shared by the heating services.</summary>
internal static class HeatingQueries
{
    public const decimal LowestTemperature = 5m;

    public const decimal HighestTemperature = 30m;

    /// <summary>The zones with everything that decides their target.</summary>
    public static IQueryable<HeatingZone> ZonesWithSchedule(this HomelabDbContext db) =>
        db.HeatingZones
            .Include(z => z.Sensors)
            .Include(z => z.LevelTemperatures)
            .Include(z => z.SwitchPoints)
            .Include(z => z.Override)
            .AsSplitQuery();

    public static async Task<Dictionary<HeatingLevel, decimal>> LevelsAsync(this HomelabDbContext db, CancellationToken cancellationToken) =>
        await db.HeatingLevels.AsNoTracking().ToDictionaryAsync(l => l.Level, l => l.Temperature, cancellationToken);

    public static Task<HeatingSettings> SettingsAsync(this HomelabDbContext db, CancellationToken cancellationToken) =>
        db.HeatingSettings.SingleAsync(s => s.Id == HeatingSettings.SingletonId, cancellationToken);

    /// <summary>Refuses a temperature outside 5–30 °C.</summary>
    public static void CheckTemperature(decimal temperature, string what)
    {
        if (temperature is < LowestTemperature or > HighestTemperature)
        {
            throw new HeatingValidationException(
                $"{what} must be between {LowestTemperature} and {HighestTemperature} °C, not {temperature}.");
        }
    }
}
