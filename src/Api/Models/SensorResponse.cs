namespace Api.Models;

/// <summary>A catalog temperature sensor and its current value.</summary>
/// <param name="Id">Logical id, e.g. <c>kitchen-thermometer-temperature</c>.</param>
/// <param name="EntityId">Home Assistant entity id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Area">Area (room), if any.</param>
/// <param name="Enabled">Whether the Worker polls it.</param>
/// <param name="Missing">Whether the last discovery no longer found it in Home Assistant.</param>
/// <param name="FirstSeenAt">When discovery first found it.</param>
/// <param name="LastSeenAt">When discovery last found it.</param>
/// <param name="Value">Current numeric value, when there is one.</param>
/// <param name="Unit">Unit of the value.</param>
/// <param name="Status">Reading status (<c>Ok</c>, <c>Unavailable</c>, ...); <c>null</c> for a missing sensor.</param>
/// <param name="LastChanged">When the value last changed.</param>
/// <param name="Estimated">The sensor reported an implausible value; <paramref name="Value"/> is its last good value.</param>
public sealed record SensorResponse(
    string Id,
    string EntityId,
    string Name,
    string? Area,
    bool Enabled,
    bool Missing,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    double? Value,
    string? Unit,
    string? Status,
    DateTimeOffset? LastChanged,
    bool Estimated);
