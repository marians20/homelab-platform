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
