namespace Actuators;

/// <summary>What one discovery run changed in the actuators.</summary>
/// <param name="Added">Switches found for the first time.</param>
/// <param name="Updated">Known switches whose name or area changed, or that came back after being missing.</param>
/// <param name="Missing">Switches no longer found in Home Assistant, newly flagged as missing.</param>
/// <param name="Total">Actuators after the run, missing ones included.</param>
public sealed record ActuatorDiscoveryResult(int Added, int Updated, int Missing, int Total);
