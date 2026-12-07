using HomeAssistantBridge.Abstractions;

namespace SensorCatalog;

/// <summary>Picks the temperature sensors out of the device list, and names them.</summary>
internal static class TemperatureEntities
{
    private const string SensorPrefix = "sensor.";

    /// <summary>
    /// Keeps <c>sensor.*</c> entities whose device class is temperature. Settings such as
    /// <c>number.*_comfort_temperature_min</c> share the device class and are left out.
    /// </summary>
    public static IEnumerable<(Device Device, DeviceEntity Entity)> From(IEnumerable<Device> devices) =>
        devices
            .SelectMany(d => d.Entities, (device, entity) => (Device: device, Entity: entity))
            .Where(x => x.Entity.Domain == "sensor"
                && string.Equals(x.Entity.DeviceClass, "temperature", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// <c>sensor.kitchen_thermometer_temperature</c> becomes <c>kitchen-thermometer-temperature</c>.
    /// Object ids are <c>[a-z0-9_]</c>, so no two entities share a logical id.
    /// </summary>
    public static string LogicalIdOf(string entityId) =>
        entityId[SensorPrefix.Length..].Replace('_', '-');
}
