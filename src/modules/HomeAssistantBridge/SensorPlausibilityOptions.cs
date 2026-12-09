using System.ComponentModel.DataAnnotations;

namespace HomeAssistantBridge;

/// <summary>
/// How implausible readings (e.g. a thermometer that glitches to 0 °C) are caught and replaced, bound from the
/// <c>SensorPlausibility</c> section.
/// </summary>
public sealed class SensorPlausibilityOptions
{
    public const string SectionName = "SensorPlausibility";

    /// <summary>Off: readings are passed on exactly as Home Assistant reports them.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>A reading further than this from the sensor's reference value is suspect.</summary>
    [Range(0.1, 100)]
    public double MaxJump { get; set; } = 5;

    /// <summary>
    /// How long the last good value stays the reference. Without one, the median of the sensor's Home Assistant
    /// history over this period is used.
    /// </summary>
    [Range(1, 48)]
    public int ReferenceHours { get; set; } = 6;

    /// <summary>How long after the last good value it replaces a suspect reading; after that the sensor is Unavailable.</summary>
    [Range(0, 1440)]
    public int HoldMinutes { get; set; } = 30;

    /// <summary>Wait between asking Home Assistant to refresh a suspect sensor and reading it again.</summary>
    [Range(0, 60)]
    public int ReReadDelaySeconds { get; set; } = 5;
}
