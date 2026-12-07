namespace Api.Models;

/// <summary>One historical value of a sensor.</summary>
/// <param name="Timestamp">When the sensor took this value.</param>
/// <param name="Value">The numeric value; <c>null</c> while the sensor was unavailable or not numeric.</param>
public sealed record SensorHistoryPointResponse(DateTimeOffset Timestamp, double? Value);
