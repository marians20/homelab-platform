namespace Api.Models;

/// <summary>An actuator (a switch the platform drives) and its current state.</summary>
/// <param name="Id">Logical id, e.g. <c>centrala</c>.</param>
/// <param name="EntityId">Home Assistant entity id, e.g. <c>switch.centrala</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="Area">Area (room), if any.</param>
/// <param name="Kind">What it drives (<c>Boiler</c>), or <c>null</c> until assigned.</param>
/// <param name="Missing">Whether the last discovery no longer found it in Home Assistant.</param>
/// <param name="FirstSeenAt">When discovery first found it.</param>
/// <param name="LastSeenAt">When discovery last found it.</param>
/// <param name="State"><c>On</c>, <c>Off</c>, <c>Unavailable</c> or <c>Unknown</c>; <c>null</c> when Home Assistant does not know it.</param>
public sealed record ActuatorResponse(
    string Id,
    string EntityId,
    string Name,
    string? Area,
    string? Kind,
    bool Missing,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    string? State);
