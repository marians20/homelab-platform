using ErrorReporting;

namespace Heating.Errors;

/// <summary>The errors the Heating module reports. Codes are <c>HEAT-</c> and four digits, never reused.</summary>
public static class Error
{
    public static readonly ErrorDefinition ZoneNotFound = new("HEAT-0001", "There is no heating zone {ZoneId}.");

    public static readonly ErrorDefinition HolidayNotFound = new("HEAT-0002", "There is no holiday {HolidayId}.");

    public static readonly ErrorDefinition HoldInThePast = new("HEAT-0003", "A hold must end in the future.");

    public static readonly ErrorDefinition SwitchPointWithoutDays = new("HEAT-0004", "Every switching point needs at least one day.");

    public static readonly ErrorDefinition SwitchPointClash = new("HEAT-0005", "Two switching points are set for {Day} at {Time:HH\\:mm}.");

    public static readonly ErrorDefinition ZoneNameTaken = new("HEAT-0006", "There is already a zone named '{Zone}'.");

    public static readonly ErrorDefinition UnknownSensors = new("HEAT-0007", "Unknown sensors: {Sensors}.");

    public static readonly ErrorDefinition UnknownTimeZone = new("HEAT-0008", "'{TimeZone}' is not a known time zone.");

    public static readonly ErrorDefinition UnknownBoiler = new("HEAT-0009", "There is no actuator '{ActuatorId}'.");

    public static readonly ErrorDefinition TemperatureOutOfRange = new("HEAT-0010", "{What} must be between {Lowest} and {Highest} °C, not {Temperature}.");

    public static readonly ErrorDefinition SettingsFileVersion = new("HEAT-0011", "This is a version {Version} file; only version {CurrentVersion} can be imported.");

    public static readonly ErrorDefinition DuplicateZoneInFile = new("HEAT-0012", "There are two zones named '{Zone}'.");

    public static readonly ErrorDefinition ZoneInFileInvalid = new("HEAT-0013", "'{Zone}': {Reason}");

    public static readonly ErrorDefinition HolidayInFileEndsBeforeStart = new("HEAT-0014", "The holiday '{Holiday}' ends before it starts.");

    public static readonly ErrorDefinition HolidayZoneNotInFile = new("HEAT-0015", "The holiday '{Holiday}' is for the zone '{Zone}', which is not in the file.");

    public static readonly ErrorDefinition HolidayEndsBeforeStart = new("HEAT-0016", "A holiday must end after it starts.");

    public static readonly ErrorDefinition HolidayZoneNotFound = new("HEAT-0017", "There is no heating zone {ZoneId}.");

    public static readonly ErrorDefinition UnknownValves = new("HEAT-0018", "Unknown valves: {Actuators}.");

    public static readonly ErrorDefinition BoilerAsValve = new("HEAT-0019", "'{ActuatorId}' is the boiler; it cannot be a zone's valve.");
}
