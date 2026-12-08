using Actuators;
using Api.Models;

namespace Api.Mappers;

internal static class ActuatorMappers
{
    public static ActuatorResponse ToResponse(this ActuatorInfo actuator) =>
        new(
            actuator.Id,
            actuator.EntityId,
            actuator.Name,
            actuator.Area,
            actuator.Kind?.ToString(),
            actuator.Missing,
            actuator.FirstSeenAt,
            actuator.LastSeenAt,
            actuator.State?.ToString());
}
