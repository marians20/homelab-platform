using Api.Models;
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
            sensor.Reading?.LastChanged);
}
