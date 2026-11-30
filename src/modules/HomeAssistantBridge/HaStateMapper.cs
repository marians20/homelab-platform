using System.Globalization;
using System.Text.Json;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;

namespace HomeAssistantBridge;

/// <summary>Translates Home Assistant wire states into domain readings.</summary>
internal static class HaStateMapper
{
    private const string UnavailableState = "unavailable";
    private const string UnknownState = "unknown";
    private const string UnitAttribute = "unit_of_measurement";

    public static SensorReading ToReading(SensorId id, HaState state)
    {
        var status = ToStatus(state.State);
        var raw = status == SensorStatus.Ok ? state.State : null;

        return new SensorReading(
            id,
            raw,
            ParseNumber(raw),
            GetUnit(state),
            status,
            state.LastChanged,
            state.LastUpdated);
    }

    public static HistoryPoint ToHistoryPoint(HaHistoryEntry entry)
    {
        var timestamp = entry.LastChanged ?? entry.LastUpdated
            ?? throw new SensorReadException(
                SensorReadFailure.InvalidResponse, "Home Assistant history entry has no timestamp.");

        var status = ToStatus(entry.State);
        var raw = status == SensorStatus.Ok ? entry.State : null;

        return new HistoryPoint(timestamp, raw, ParseNumber(raw), status);
    }

    internal static SensorStatus ToStatus(string? state) => state switch
    {
        null or "" => SensorStatus.Unknown,
        _ when state.Equals(UnavailableState, StringComparison.OrdinalIgnoreCase) => SensorStatus.Unavailable,
        _ when state.Equals(UnknownState, StringComparison.OrdinalIgnoreCase) => SensorStatus.Unknown,
        _ => SensorStatus.Ok,
    };

    /// <summary>
    /// HA always serialises state as a string and uses '.' as decimal separator regardless of locale.
    /// Non-numeric states ("on", "home", ...) and non-finite values yield <c>null</c>.
    /// </summary>
    internal static double? ParseNumber(string? raw) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : null;

    private static string? GetUnit(HaState state) =>
        state.Attributes is not null
        && state.Attributes.TryGetValue(UnitAttribute, out var unit)
        && unit.ValueKind == JsonValueKind.String
        && unit.GetString() is { Length: > 0 } text
            ? text
            : null;
}
