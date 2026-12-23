using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging;
using Persistence.Entities;

namespace Heating;

/// <summary>The log messages of the Heating project, generated at compile time.</summary>
internal static partial class HeatingLog
{
    [LoggerMessage(LogLevel.Warning, "Heating wants the boiler {State}, but no actuator is the boiler")]
    public static partial void NoBoiler(this ILogger logger, string state);

    [LoggerMessage(LogLevel.Information, "Boiler {Boiler} is already {State}. {Reason}")]
    public static partial void BoilerAlreadySet(this ILogger logger, string boiler, SwitchState state, string reason);

    [LoggerMessage(LogLevel.Warning, "Boiler {Boiler} was {Actual}; setting it back {Wanted}. {Reason}")]
    public static partial void BoilerSetBack(this ILogger logger, string boiler, SwitchState actual, SwitchState wanted, string reason);

    [LoggerMessage(LogLevel.Information, "Boiler {Boiler} ({EntityId}) turned {Wanted}, Home Assistant reports {State}. {Reason}")]
    public static partial void BoilerSwitched(this ILogger logger, string boiler, string entityId, SwitchState wanted, SwitchState state, string reason);

    [LoggerMessage(LogLevel.Information, "Valve {Valve} ({EntityId}) turned {Wanted}, Home Assistant reports {State}. {Reason}")]
    public static partial void ValveSwitched(this ILogger logger, string valve, string entityId, SwitchState wanted, SwitchState state, string reason);

    [LoggerMessage(LogLevel.Information, "The boiler is on but no zone asks for heat through a valve; keeping valves {@Valves} open")]
    public static partial void ValvesKeptOpenForFlow(this ILogger logger, IReadOnlySet<string> valves);

    [LoggerMessage(LogLevel.Warning, "More than one actuator is a Boiler; set the boiler in the heating settings")]
    public static partial void SeveralBoilers(this ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Heating controller could not reach Home Assistant, will retry ({Failure}): {Message}")]
    public static partial void ControllerCannotReachHomeAssistant(this ILogger logger, SensorReadFailure failure, string message);

    [LoggerMessage(LogLevel.Error, "Heating controller run failed, will retry.")]
    public static partial void ControllerRunFailed(this ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "Heating holiday {HolidayId} added: {@Holiday}")]
    public static partial void HolidayAdded(this ILogger logger, int holidayId, HolidayDefinition holiday);

    [LoggerMessage(LogLevel.Information, "Heating holiday {HolidayId} changed: {@Holiday}")]
    public static partial void HolidayChanged(this ILogger logger, int holidayId, HolidayDefinition holiday);

    [LoggerMessage(LogLevel.Information, "Heating holiday {HolidayId} deleted")]
    public static partial void HolidayDeleted(this ILogger logger, int holidayId);

    [LoggerMessage(LogLevel.Information, "Heating settings changed: {@Settings}")]
    public static partial void SettingsChanged(this ILogger logger, HeatingSettingsInfo settings);

    [LoggerMessage(LogLevel.Information, "Heating turned {State}")]
    public static partial void HeatingSwitched(this ILogger logger, string state);

    [LoggerMessage(LogLevel.Information, "Heating levels changed: {@Levels}")]
    public static partial void LevelsChanged(this ILogger logger, IReadOnlyDictionary<HeatingLevel, decimal> levels);

    [LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} '{Zone}' added")]
    public static partial void ZoneAdded(this ILogger logger, int zoneId, string zone);

    [LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} '{Zone}' changed")]
    public static partial void ZoneChanged(this ILogger logger, int zoneId, string zone);

    [LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} deleted")]
    public static partial void ZoneDeleted(this ILogger logger, int zoneId);

    [LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} '{Zone}' has a new program of {Points} points")]
    public static partial void ZoneProgramSet(this ILogger logger, int zoneId, string zone, int points);

    [LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} '{Zone}' is back on its schedule")]
    public static partial void ZoneOverrideEnded(this ILogger logger, int zoneId, string zone);

    [LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} '{Zone}': {Kind} {Temperature} until {Until}")]
    public static partial void ZoneOverrideSet(this ILogger logger, int zoneId, string zone, HeatingOverrideKind kind, decimal? temperature, DateTimeOffset until);

    [LoggerMessage(LogLevel.Information, "Settings imported from a file exported at {ExportedAt}: {Zones} zones, {Holidays} holidays, {Sensors} sensors, {Actuators} actuators, warnings {@Warnings}")]
    public static partial void SettingsImported(this ILogger logger, DateTimeOffset exportedAt, int zones, int holidays, int sensors, int actuators, IReadOnlyList<string> warnings);
}
