using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging;

namespace HomeAssistantBridge;

/// <summary>The log messages of the HomeAssistantBridge project, generated at compile time.</summary>
internal static partial class HomeAssistantBridgeLog
{
    [LoggerMessage(LogLevel.Warning, "Sensor {SensorId} reported {Value}, implausible even after a re-read; using its last good value {Estimate} instead")]
    public static partial void ImplausibleReadingEstimated(this ILogger logger, SensorId sensorId, string? value, string? estimate);

    [LoggerMessage(LogLevel.Warning, "Sensor {SensorId} reported {Value}, implausible even after a re-read, and has no recent good value; treating it as unavailable")]
    public static partial void ImplausibleReadingUnavailable(this ILogger logger, SensorId sensorId, string? value);

    [LoggerMessage(LogLevel.Information, "Sensor {SensorId} reported {Value}, which looked implausible; re-read as {ReRead}")]
    public static partial void ImplausibleReadingReRead(this ILogger logger, SensorId sensorId, string? value, string? reRead);

    [LoggerMessage(LogLevel.Debug, "History of sensor {SensorId} could not be read: {Message}")]
    public static partial void HistoryUnreadable(this ILogger logger, SensorId sensorId, string message);

    [LoggerMessage(LogLevel.Debug, "Sensor {SensorId} could not be refreshed: {Message}")]
    public static partial void RefreshFailed(this ILogger logger, SensorId sensorId, string message);

    [LoggerMessage(LogLevel.Debug, "Suspect sensors could not be read again: {Message}")]
    public static partial void ReReadFailed(this ILogger logger, string message);

    [LoggerMessage(LogLevel.Information, "Connected to Home Assistant {Version} WebSocket API at {Uri}")]
    public static partial void WebSocketConnected(this ILogger logger, string? version, Uri uri);

    [LoggerMessage(LogLevel.Warning, "Home Assistant WebSocket connection ended: {Reason}")]
    public static partial void WebSocketEnded(this ILogger logger, string reason);

    [LoggerMessage(LogLevel.Debug, "Home Assistant WebSocket subscription {SubscriptionId} could not be ended: {Message}")]
    public static partial void WebSocketUnsubscribeFailed(this ILogger logger, int subscriptionId, string message);

    [LoggerMessage(LogLevel.Debug, "Ignoring Home Assistant WebSocket message of type {Type}")]
    public static partial void WebSocketMessageIgnored(this ILogger logger, string? type);

    [LoggerMessage(LogLevel.Warning, "Ignoring malformed Home Assistant WebSocket message")]
    public static partial void WebSocketMessageMalformed(this ILogger logger, Exception exception);
}
