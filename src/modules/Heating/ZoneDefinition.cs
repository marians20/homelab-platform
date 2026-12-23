using System.ComponentModel.DataAnnotations;
using Persistence.Entities;

namespace Heating;

/// <summary>What a zone is: a name, a minimum, its sensors, any level temperatures of its own, and its valves.</summary>
/// <param name="Name">The name, e.g. <c>Living Room</c>. Unique.</param>
/// <param name="MinimumTemperature">Below this, in °C, the zone starts the boiler whatever the schedule says.</param>
/// <param name="SensorIds">The logical ids of the temperature sensors whose average is the zone's temperature.</param>
/// <param name="LevelTemperatures">Levels this zone heats to a temperature of its own, e.g. <c>{ "Comfort": 20 }</c>.</param>
/// <param name="ValveIds">
/// The logical ids of the actuators (electrovalves) that open the zone's circuit while it asks for heat. Zones may
/// share a valve; the boiler cannot be one.
/// </param>
public sealed record ZoneDefinition(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    [Range(5, 25)] decimal MinimumTemperature = 16m,
    IReadOnlyList<string>? SensorIds = null,
    IReadOnlyDictionary<HeatingLevel, decimal>? LevelTemperatures = null,
    IReadOnlyList<string>? ValveIds = null);
