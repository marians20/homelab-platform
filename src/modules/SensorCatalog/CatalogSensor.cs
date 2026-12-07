using HomeAssistantBridge.Abstractions;

namespace SensorCatalog;

/// <summary>A temperature sensor in the catalog, with its current reading.</summary>
/// <param name="Id">Logical id the rest of the platform uses, derived from the entity id.</param>
/// <param name="EntityId">Home Assistant entity id, e.g. <c>sensor.kitchen_thermometer_temperature</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="Area">Area (room) of the sensor's device, if any.</param>
/// <param name="Enabled">Whether the Worker polls it.</param>
/// <param name="Missing">Whether the last discovery no longer found it in Home Assistant.</param>
/// <param name="FirstSeenAt">When discovery first found it.</param>
/// <param name="LastSeenAt">When discovery last found it.</param>
/// <param name="Reading">The current reading; <c>null</c> for a missing sensor.</param>
public sealed record CatalogSensor(
    SensorId Id,
    string EntityId,
    string Name,
    string? Area,
    bool Enabled,
    bool Missing,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    SensorReading? Reading);
