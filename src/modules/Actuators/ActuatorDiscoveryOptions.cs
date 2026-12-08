using System.ComponentModel.DataAnnotations;

namespace Actuators;

/// <summary>Settings of the periodic actuator discovery, bound to the <c>ActuatorDiscovery</c> section.</summary>
public sealed class ActuatorDiscoveryOptions
{
    public const string SectionName = "ActuatorDiscovery";

    /// <summary>Minutes between two discovery runs. The first run is at startup.</summary>
    [Range(1, 24 * 60)]
    public int IntervalMinutes { get; set; } = 60;
}
