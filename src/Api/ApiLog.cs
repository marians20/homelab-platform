using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;

namespace Api;

/// <summary>The log messages of the Api project, generated at compile time.</summary>
internal static partial class ApiLog
{
    [LoggerMessage(LogLevel.Debug, "Sensor {SensorId} = {Value} {Unit} ({Status})")]
    public static partial void SensorReadingReceived(this ILogger logger, string sensorId, string? value, string? unit, SensorState status);

    [LoggerMessage(LogLevel.Warning, "Sensor {SensorId} went from {PreviousStatus} to {Status} at {ChangedAt:u}")]
    public static partial void SensorStatusChanged(this ILogger logger, string sensorId, SensorState previousStatus, SensorState status, DateTimeOffset changedAt);

    [LoggerMessage(LogLevel.Warning, "Home Assistant request failed ({Failure})")]
    public static partial void HomeAssistantRequestFailed(this ILogger logger, Exception exception, SensorReadFailure failure);
}
