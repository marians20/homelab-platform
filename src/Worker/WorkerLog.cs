using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Worker;

/// <summary>The log messages of the Worker project, generated at compile time.</summary>
internal static partial class WorkerLog
{
    [LoggerMessage(LogLevel.Warning, "No sensors to poll: the catalog has no enabled sensors. Run discovery or enable some.")]
    public static partial void NoSensorsToPoll(this ILogger logger);

    [LoggerMessage(LogLevel.Information, "Sensor {SensorId} = {Value} {Unit} ({Status}{Estimated}, changed {LastChanged:u})")]
    public static partial void SensorPolled(this ILogger logger, SensorId sensorId, string? value, string? unit, SensorStatus status, string estimated, DateTimeOffset lastChanged);

    [LoggerMessage(LogLevel.Warning, "Sensor poll failed, will retry next interval: {Message}")]
    public static partial void SensorPollFailedTransiently(this ILogger logger, string message);

    [LoggerMessage(LogLevel.Error, "Sensor poll failed ({Failure}): {Message}")]
    public static partial void SensorPollFailed(this ILogger logger, Exception exception, SensorReadFailure failure, string message);

    [LoggerMessage(LogLevel.Error, "Sensor poll failed, will retry next interval.")]
    public static partial void SensorPollCrashed(this ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "Home Assistant has {Count} devices")]
    public static partial void DeviceCount(this ILogger logger, int count);

    [LoggerMessage(LogLevel.Information, "Device {Name} ({Manufacturer} {Model}) in {Area}")]
    public static partial void DeviceListed(this ILogger logger, string? name, string manufacturer, string model, string area);

    [LoggerMessage(LogLevel.Information, "    {EntityId} = {State} {Unit} [{DeviceClass}] {Name}")]
    public static partial void EntityListed(this ILogger logger, string entityId, string? state, string? unit, string? deviceClass, string? name);

    [LoggerMessage(LogLevel.Error, "Listing Home Assistant devices failed ({Failure}): {Message}")]
    public static partial void ListingDevicesFailed(this ILogger logger, Exception exception, SensorReadFailure failure, string message);

    [LoggerMessage("Health check {Name}: {Status} - {Description}")]
    public static partial void HealthCheck(this ILogger logger, LogLevel level, string name, HealthStatus status, string? description);

    [LoggerMessage(LogLevel.Warning, "Publishing sensor {SensorId} failed.")]
    public static partial void PublishingSensorFailed(this ILogger logger, Exception exception, string sensorId);
}
