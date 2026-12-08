using System.ComponentModel.DataAnnotations;
using Persistence.Entities;

namespace Heating;

/// <summary>
/// Everything that configures the heating, in a form that can be copied to another database: the controller
/// settings, levels, zones with their programs, holidays, which sensors are polled and which actuator is the boiler.
/// Sensors and actuators are referred to by logical id, the same on every machine that reads the same Home Assistant.
/// Holds and boosts are not part of it.
/// </summary>
/// <param name="Version">The format's version; <see cref="CurrentVersion"/>.</param>
/// <param name="ExportedAt">When it was exported.</param>
/// <param name="Heating">The controller settings. <see cref="HeatingSettingsInfo.Enabled"/> is never imported.</param>
/// <param name="Levels">The level temperatures.</param>
/// <param name="Zones">The zones.</param>
/// <param name="Holidays">The holidays, past ones included.</param>
/// <param name="Sensors">The temperature sensors.</param>
/// <param name="Actuators">The actuators.</param>
public sealed record SettingsFile(
    int Version,
    DateTimeOffset ExportedAt,
    [Required] HeatingSettingsInfo Heating,
    [Required] IReadOnlyDictionary<HeatingLevel, decimal> Levels,
    [Required] IReadOnlyList<ZoneSettings> Zones,
    [Required] IReadOnlyList<HolidaySettings> Holidays,
    [Required] IReadOnlyList<SensorSettings> Sensors,
    [Required] IReadOnlyList<ActuatorSettings> Actuators)
{
    /// <summary>The version this code writes and reads.</summary>
    public const int CurrentVersion = 1;
}
