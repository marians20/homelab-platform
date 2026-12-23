using System.Diagnostics.CodeAnalysis;
using ErrorReporting;

namespace Heating.Errors;

/// <summary>Throws the exception for each <see cref="Error"/>: <see cref="NotFoundException"/> or <see cref="ValidationException"/>.</summary>
/// <remarks>A method that returns <c>T</c> never returns; it can stand where an expression is needed, e.g. after <c>??</c>.</remarks>
internal static class Throw
{
    [DoesNotReturn]
    public static void ZoneNotFound(int zoneId) => throw NotFound(Error.ZoneNotFound, zoneId);

    [DoesNotReturn]
    public static T ZoneNotFound<T>(int zoneId) => throw NotFound(Error.ZoneNotFound, zoneId);

    [DoesNotReturn]
    public static void HolidayNotFound(int holidayId) => throw NotFound(Error.HolidayNotFound, holidayId);

    [DoesNotReturn]
    public static T HolidayNotFound<T>(int holidayId) => throw NotFound(Error.HolidayNotFound, holidayId);

    [DoesNotReturn]
    public static void HoldInThePast() => throw Invalid(Error.HoldInThePast);

    [DoesNotReturn]
    public static void SwitchPointWithoutDays() => throw Invalid(Error.SwitchPointWithoutDays);

    [DoesNotReturn]
    public static void SwitchPointClash(DayOfWeek day, TimeOnly time) => throw Invalid(Error.SwitchPointClash, day, time);

    [DoesNotReturn]
    public static void ZoneNameTaken(string zone) => throw Invalid(Error.ZoneNameTaken, zone);

    [DoesNotReturn]
    public static void UnknownSensors(IEnumerable<string> sensorIds) => throw Invalid(Error.UnknownSensors, string.Join(", ", sensorIds));

    [DoesNotReturn]
    public static void UnknownTimeZone(string timeZone) => throw Invalid(Error.UnknownTimeZone, timeZone);

    [DoesNotReturn]
    public static void UnknownBoiler(string actuatorId) => throw Invalid(Error.UnknownBoiler, actuatorId);

    [DoesNotReturn]
    public static void TemperatureOutOfRange(string what, decimal lowest, decimal highest, decimal temperature) =>
        throw Invalid(Error.TemperatureOutOfRange, what, lowest, highest, temperature);

    [DoesNotReturn]
    public static void SettingsFileVersion(int version, int currentVersion) => throw Invalid(Error.SettingsFileVersion, version, currentVersion);

    [DoesNotReturn]
    public static void DuplicateZoneInFile(string zone) => throw Invalid(Error.DuplicateZoneInFile, zone);

    [DoesNotReturn]
    public static void ZoneInFileInvalid(string zone, ValidationException reason) =>
        throw new ValidationException(Error.ZoneInFileInvalid.Code, Error.ZoneInFileInvalid.Format(zone, reason.Message), reason);

    [DoesNotReturn]
    public static void HolidayInFileEndsBeforeStart(string holiday) => throw Invalid(Error.HolidayInFileEndsBeforeStart, holiday);

    [DoesNotReturn]
    public static void HolidayZoneNotInFile(string holiday, string zone) => throw Invalid(Error.HolidayZoneNotInFile, holiday, zone);

    [DoesNotReturn]
    public static void HolidayEndsBeforeStart() => throw Invalid(Error.HolidayEndsBeforeStart);

    [DoesNotReturn]
    public static void HolidayZoneNotFound(int zoneId) => throw Invalid(Error.HolidayZoneNotFound, zoneId);

    [DoesNotReturn]
    public static void UnknownValves(IEnumerable<string> actuatorIds) => throw Invalid(Error.UnknownValves, string.Join(", ", actuatorIds));

    [DoesNotReturn]
    public static void BoilerAsValve(string actuatorId) => throw Invalid(Error.BoilerAsValve, actuatorId);

    private static NotFoundException NotFound(ErrorDefinition error, params object?[] values) => new(error.Code, error.Format(values));

    private static ValidationException Invalid(ErrorDefinition error, params object?[] values) => new(error.Code, error.Format(values));
}
