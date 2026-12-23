using Persistence.Entities;

namespace Heating;

/// <summary>A heating zone with everything set on it.</summary>
/// <param name="Id">The zone's id.</param>
/// <param name="Name">The name.</param>
/// <param name="MinimumTemperature">Below this, in °C, the zone starts the boiler whatever the schedule says.</param>
/// <param name="SensorIds">The logical ids of its temperature sensors.</param>
/// <param name="LevelTemperatures">Levels it heats to a temperature of its own.</param>
/// <param name="Program">The weekly program, ordered by time.</param>
/// <param name="Override">The manual hold or boost, if one is running.</param>
/// <param name="ValveIds">The logical ids of its valves, which open while it asks for heat.</param>
public sealed record ZoneInfo(
    int Id,
    string Name,
    decimal MinimumTemperature,
    IReadOnlyList<string> SensorIds,
    IReadOnlyDictionary<HeatingLevel, decimal> LevelTemperatures,
    IReadOnlyList<SwitchPointInfo> Program,
    OverrideInfo? Override,
    IReadOnlyList<string> ValveIds);
