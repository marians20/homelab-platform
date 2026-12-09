namespace Messaging.Sensors;

/// <summary>One reading of one sensor, published every time the sensor is polled.</summary>
/// <remarks>Routing key <c>reading.{SensorId}</c>. Add fields only; never rename or remove them.</remarks>
/// <param name="SensorId">The logical sensor id, e.g. <c>living-room.temperature</c>.</param>
/// <param name="RawValue">The value as the source reported it, e.g. <c>21.5</c> or <c>on</c>.</param>
/// <param name="NumericValue">The value as a number, when it is one.</param>
/// <param name="Unit">The unit, e.g. <c>°C</c>, when the sensor has one.</param>
/// <param name="Status">Whether the value could be read.</param>
/// <param name="LastChanged">When the value or status last changed.</param>
/// <param name="LastUpdated">When the source last reported the sensor, changed or not.</param>
/// <param name="Estimated">The source reported an implausible value; this is the sensor's last good value in its place.</param>
public sealed record SensorReadingMessage(
    string SensorId,
    string? RawValue,
    double? NumericValue,
    string? Unit,
    SensorState Status,
    DateTimeOffset LastChanged,
    DateTimeOffset LastUpdated,
    bool Estimated = false);
