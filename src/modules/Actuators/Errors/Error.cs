using ErrorReporting;

namespace Actuators.Errors;

/// <summary>The errors the Actuators module reports. Codes are <c>ACT-</c> and four digits, never reused.</summary>
public static class Error
{
    public static readonly ErrorDefinition ActuatorNotFound = new("ACT-0001", "There is no actuator '{ActuatorId}'. Run discovery, or check the id.");
}
