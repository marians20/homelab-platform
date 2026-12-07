using System.ComponentModel.DataAnnotations;

namespace Worker;

/// <summary>How often <see cref="BackgroundWorker"/> polls the sensors of the catalog.</summary>
public sealed class SensorPollingOptions
{
    public const string SectionName = "SensorPolling";

    [Range(1, 86_400)]
    public int IntervalSeconds { get; set; } = 30;

    /// <summary>Logs every device and entity once at startup, for troubleshooting.</summary>
    public bool ListDevicesOnStartup { get; set; }
}
