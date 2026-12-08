namespace Heating;

/// <summary>A zone's target right now.</summary>
/// <param name="ZoneId">The zone's id.</param>
/// <param name="Name">The zone's name.</param>
/// <param name="MinimumTemperature">The zone's minimum, in °C.</param>
/// <param name="Target">The target and what decided it.</param>
public sealed record ZoneTargetInfo(int ZoneId, string Name, decimal MinimumTemperature, ZoneTarget Target);
