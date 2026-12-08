using HomeAssistantBridge.Abstractions;
using Persistence.Entities;

namespace Actuators;

/// <summary>An actuator (a switch the platform drives) and its current state.</summary>
/// <param name="Id">Logical id, derived from the entity id: <c>switch.centrala</c> is <c>centrala</c>.</param>
/// <param name="EntityId">Home Assistant entity id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Area">Area (room) of the switch's device, if any.</param>
/// <param name="Kind">What it drives, e.g. <see cref="ActuatorKind.Boiler"/>; <c>null</c> until assigned.</param>
/// <param name="Missing">Whether the last discovery no longer found it in Home Assistant.</param>
/// <param name="FirstSeenAt">When discovery first found it.</param>
/// <param name="LastSeenAt">When discovery last found it.</param>
/// <param name="State">Its current state; <c>null</c> when Home Assistant does not know it.</param>
public sealed record ActuatorInfo(
    string Id,
    string EntityId,
    string Name,
    string? Area,
    ActuatorKind? Kind,
    bool Missing,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    SwitchState? State);
