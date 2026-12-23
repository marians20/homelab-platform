using Persistence.Entities;

namespace Heating;

/// <summary>A zone as the heating controller last saw it.</summary>
/// <param name="ZoneId">The zone's id.</param>
/// <param name="Name">The zone's name.</param>
/// <param name="Temperature">The average of its usable readings, in °C; <c>null</c> when it had none.</param>
/// <param name="MinimumTemperature">Its minimum, in °C.</param>
/// <param name="TargetTemperature">Its target, in °C.</param>
/// <param name="Source">What decided the target.</param>
/// <param name="Level">The level the target comes from, if any.</param>
/// <param name="Lead">Whether the zone led.</param>
/// <param name="LeadDemand">Whether it asked for heat to reach its target.</param>
/// <param name="GuardDemand">Whether it asked for heat because it was below its minimum.</param>
/// <param name="EvaluatedAt">When the controller looked at it.</param>
/// <param name="ValvesOpen">
/// Whether the controller had its valves open; <c>null</c> when the zone has no valves, or the controller left them
/// alone because heating is off.
/// </param>
public sealed record ZoneStatusInfo(
    int ZoneId,
    string Name,
    decimal? Temperature,
    decimal MinimumTemperature,
    decimal TargetTemperature,
    TargetSource Source,
    HeatingLevel? Level,
    bool Lead,
    bool LeadDemand,
    bool GuardDemand,
    DateTimeOffset EvaluatedAt,
    bool? ValvesOpen);
