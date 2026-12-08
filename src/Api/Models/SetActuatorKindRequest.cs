using Persistence.Entities;

namespace Api.Models;

/// <summary>What an actuator drives.</summary>
/// <param name="Kind">The kind, e.g. <c>Boiler</c>; <c>null</c> to clear it.</param>
public sealed record SetActuatorKindRequest(ActuatorKind? Kind);
