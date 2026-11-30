using System.ComponentModel.DataAnnotations;

namespace Worker;

/// <summary>Which sensors <see cref="BackgroundWorker"/> polls, and how often.</summary>
public sealed class SensorPollingOptions
{
    public const string SectionName = "SensorPolling";

    [Range(1, 86_400)]
    public int IntervalSeconds { get; set; } = 30;

    /// <summary>Logical sensor ids, as configured under <c>HomeAssistant:Sensors</c>.</summary>
    public List<string> Sensors { get; set; } = [];

    /// <summary>Logs every device and entity once at startup, to help fill in <c>HomeAssistant:Sensors</c>.</summary>
    public bool ListDevicesOnStartup { get; set; }
}
