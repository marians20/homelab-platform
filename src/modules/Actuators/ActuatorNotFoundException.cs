namespace Actuators;

/// <summary>No actuator has the given logical id.</summary>
public sealed class ActuatorNotFoundException(string id)
    : Exception($"There is no actuator '{id}'. Run discovery, or check the id.")
{
    public string Id { get; } = id;
}
