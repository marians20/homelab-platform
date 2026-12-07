using System.ComponentModel.DataAnnotations;

namespace SensorCatalog;

/// <summary>Settings of the periodic discovery, bound to the <c>SensorDiscovery</c> section.</summary>
public sealed class SensorDiscoveryOptions
{
    public const string SectionName = "SensorDiscovery";

    /// <summary>Minutes between two discovery runs. The first run is at startup.</summary>
    [Range(1, 24 * 60)]
    public int IntervalMinutes { get; set; } = 60;
}
