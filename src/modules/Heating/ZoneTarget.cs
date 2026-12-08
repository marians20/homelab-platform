using Persistence.Entities;

namespace Heating;

/// <summary>The temperature a zone should be at right now, and why.</summary>
/// <param name="Temperature">The target, in °C.</param>
/// <param name="Level">The level the target comes from; <c>null</c> for a hold or while heating is off.</param>
/// <param name="Source">What decided it.</param>
/// <param name="Lead">Whether the zone decides when the boiler runs.</param>
/// <param name="Until">When the target next changes, if known.</param>
public sealed record ZoneTarget(
    decimal Temperature,
    HeatingLevel? Level,
    TargetSource Source,
    bool Lead,
    DateTimeOffset? Until);
