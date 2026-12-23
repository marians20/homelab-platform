using System.ComponentModel.DataAnnotations;
using Persistence.Entities;

namespace Heating;

/// <summary>A zone in a <see cref="SettingsFile"/>.</summary>
/// <param name="Name">The name. Unique; holidays refer to the zone by it.</param>
/// <param name="MinimumTemperature">Below this, in °C, the zone starts the boiler whatever the schedule says.</param>
/// <param name="SensorIds">The logical ids of its temperature sensors.</param>
/// <param name="LevelTemperatures">Levels this zone heats to a temperature of its own.</param>
/// <param name="Program">Its weekly program.</param>
/// <param name="ValveIds">The logical ids of its valves; absent from files exported before zones had valves.</param>
public sealed record ZoneSettings(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    [Range(5, 25)] decimal MinimumTemperature,
    [Required] IReadOnlyList<string> SensorIds,
    [Required] IReadOnlyDictionary<HeatingLevel, decimal> LevelTemperatures,
    [Required] IReadOnlyList<SwitchPointInfo> Program,
    IReadOnlyList<string>? ValveIds = null);
