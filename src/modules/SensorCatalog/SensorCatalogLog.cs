using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging;

namespace SensorCatalog;

/// <summary>The log messages of the SensorCatalog project, generated at compile time.</summary>
internal static partial class SensorCatalogLog
{
    [LoggerMessage(LogLevel.Information, "Sensor discovery: {Added} added, {Updated} updated, {Missing} missing, {Total} in the catalog")]
    public static partial void SensorsDiscovered(this ILogger logger, int added, int updated, int missing, int total);

    [LoggerMessage(LogLevel.Warning, "Sensor discovery failed, will retry next interval ({Failure}): {Message}")]
    public static partial void DiscoveryFailedTransiently(this ILogger logger, SensorReadFailure failure, string message);

    [LoggerMessage(LogLevel.Error, "Sensor discovery failed, will retry next interval.")]
    public static partial void DiscoveryCrashed(this ILogger logger, Exception exception);
}
