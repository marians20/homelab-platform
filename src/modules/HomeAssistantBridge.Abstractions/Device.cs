namespace HomeAssistantBridge.Abstractions;

/// <summary>A physical or logical device known to the source (e.g. a thermostat).</summary>
/// <param name="Id">The source's device id.</param>
/// <param name="Name">Display name (the user's override if one is set).</param>
/// <param name="Manufacturer">Manufacturer, if known.</param>
/// <param name="Model">Model, if known.</param>
/// <param name="Area">Name of the area (room) the device is assigned to, if any.</param>
/// <param name="Entities">The device's enabled entities, ordered by entity id.</param>
public sealed record Device(
    string Id,
    string Name,
    string? Manufacturer,
    string? Model,
    string? Area,
    IReadOnlyList<DeviceEntity> Entities);

/// <summary>One entity (sensor, switch, ...) exposed by a <see cref="Device"/>.</summary>
/// <param name="EntityId">The source's entity id, e.g. <c>sensor.living_room_temperature</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="Domain">Entity type, e.g. <c>sensor</c>, <c>binary_sensor</c>, <c>switch</c>.</param>
/// <param name="DeviceClass">What the entity measures, e.g. <c>temperature</c>, if the source says.</param>
/// <param name="Unit">Unit of measurement, if any.</param>
/// <param name="State">Current raw state, or <c>null</c> if the source has no state for it.</param>
public sealed record DeviceEntity(
    string EntityId,
    string Name,
    string Domain,
    string? DeviceClass,
    string? Unit,
    string? State);
