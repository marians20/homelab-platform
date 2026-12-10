using Api.Models;
using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using SensorCatalog;

namespace Api.Mappers;

internal static class SensorMappers
{
    public static SensorResponse ToResponse(this CatalogSensor sensor) =>
        new(
            sensor.Id.Value,
            sensor.EntityId,
            sensor.Name,
            sensor.Area,
            sensor.Enabled,
            sensor.Missing,
            sensor.FirstSeenAt,
            sensor.LastSeenAt,
            sensor.Reading?.NumericValue,
            sensor.Reading?.Unit,
            sensor.Reading?.Status.ToString(),
            sensor.Reading?.LastChanged,
            sensor.Reading?.Estimated ?? false);

    public static SensorReading ToReading(this SensorReadingMessage message) =>
        new(
            message.SensorId,
            message.RawValue,
            message.NumericValue,
            message.Unit,
            message.Status switch
            {
                SensorState.Ok => SensorStatus.Ok,
                SensorState.Unavailable => SensorStatus.Unavailable,
                _ => SensorStatus.Unknown,
            },
            message.LastChanged,
            message.LastUpdated,
            message.Estimated);

    public static SensorReadingMessage ToMessage(this SensorReading reading) =>
        new(
            reading.Id.Value,
            reading.RawValue,
            reading.NumericValue,
            reading.Unit,
            reading.Status switch
            {
                SensorStatus.Ok => SensorState.Ok,
                SensorStatus.Unavailable => SensorState.Unavailable,
                _ => SensorState.Unknown,
            },
            reading.LastChanged,
            reading.LastUpdated,
            reading.Estimated);

    public static SensorReadingUpdate ToUpdate(this SensorReadingMessage message) =>
        new(
            message.SensorId,
            message.NumericValue,
            message.Unit,
            message.Status.ToString(),
            message.LastChanged,
            message.Estimated);

    public static SensorHistoryPointResponse ToResponse(this HistoryPoint point) =>
        new(point.Timestamp, point.Status == SensorStatus.Ok ? point.NumericValue : null);
}
