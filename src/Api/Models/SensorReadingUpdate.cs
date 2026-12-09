namespace Api.Models;

/// <summary>A new reading of one sensor, pushed over <c>/hubs/sensors</c>. Same field names as <see cref="SensorResponse"/>.</summary>
/// <param name="Id">Logical id.</param>
/// <param name="Value">Numeric value, when there is one.</param>
/// <param name="Unit">Unit of the value.</param>
/// <param name="Status">Reading status (<c>Ok</c>, <c>Unavailable</c>, ...).</param>
/// <param name="LastChanged">When the value last changed.</param>
/// <param name="Estimated">The sensor reported an implausible value; <paramref name="Value"/> is its last good value.</param>
public sealed record SensorReadingUpdate(
    string Id,
    double? Value,
    string? Unit,
    string Status,
    DateTimeOffset LastChanged,
    bool Estimated);
