using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging;

namespace Actuators;

/// <summary>The log messages of the Actuators project, generated at compile time.</summary>
internal static partial class ActuatorsLog
{
    [LoggerMessage(LogLevel.Information, "Actuator discovery: {Added} added, {Updated} updated, {Missing} missing, {Total} actuators")]
    public static partial void ActuatorsDiscovered(this ILogger logger, int added, int updated, int missing, int total);

    [LoggerMessage(LogLevel.Information, "Actuator {ActuatorId} ({EntityId}) is now kind {Kind}")]
    public static partial void KindChanged(this ILogger logger, string actuatorId, string entityId, string kind);

    [LoggerMessage(LogLevel.Information, "Actuator {ActuatorId} ({EntityId}, {Kind}) turned {Requested}; Home Assistant reports {State}")]
    public static partial void Switched(this ILogger logger, string actuatorId, string entityId, string kind, string requested, SwitchState state);

    [LoggerMessage(LogLevel.Warning, "Actuator discovery failed, will retry next interval ({Failure}): {Message}")]
    public static partial void DiscoveryFailedTransiently(this ILogger logger, SensorReadFailure failure, string message);

    [LoggerMessage(LogLevel.Error, "Actuator discovery failed, will retry next interval.")]
    public static partial void DiscoveryCrashed(this ILogger logger, Exception exception);
}
