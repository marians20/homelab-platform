namespace HomeAssistantBridge.Abstractions;

/// <summary>A point-in-time reading of a sensor.</summary>
/// <param name="Id">Logical sensor id that was requested.</param>
/// <param name="RawValue">Value exactly as reported by the source; <c>null</c> when not <see cref="SensorStatus.Ok"/>.</param>
/// <param name="NumericValue">Parsed numeric value, when the raw value is numeric.</param>
/// <param name="Unit">Unit of measurement, if the source provides one.</param>
/// <param name="Status">Whether the reading carries a usable value.</param>
/// <param name="LastChanged">When the value last changed.</param>
/// <param name="LastUpdated">When the source last refreshed the sensor (may be later than <paramref name="LastChanged"/>).</param>
/// <param name="Estimated">
/// The source reported an implausible value (e.g. a 0 °C glitch), and this is the sensor's last good value in its place.
/// </param>
public sealed record SensorReading(
    SensorId Id,
    string? RawValue,
    double? NumericValue,
    string? Unit,
    SensorStatus Status,
    DateTimeOffset LastChanged,
    DateTimeOffset LastUpdated,
    bool Estimated = false);
