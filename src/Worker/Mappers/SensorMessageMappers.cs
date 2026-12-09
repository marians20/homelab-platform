using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;

namespace Worker.Mappers;

/// <summary>Turns Home Assistant readings into the sensor messages other services consume.</summary>
internal static class SensorMessageMappers
{
    public static SensorReadingMessage ToMessage(this SensorReading reading) => new(
        reading.Id.Value,
        reading.RawValue,
        reading.NumericValue,
        reading.Unit,
        reading.Status.ToState(),
        reading.LastChanged,
        reading.LastUpdated,
        reading.Estimated);

    public static SensorState ToState(this SensorStatus status) => status switch
    {
        SensorStatus.Ok => SensorState.Ok,
        SensorStatus.Unavailable => SensorState.Unavailable,
        SensorStatus.Unknown => SensorState.Unknown,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "No sensor message state for this status."),
    };
}
