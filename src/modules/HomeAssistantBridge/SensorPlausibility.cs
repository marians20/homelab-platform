using System.Globalization;
using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge;

/// <summary>
/// Remembers each sensor's last good value and decides whether a reading is plausible. Kept in memory and shared by
/// every reader in the process.
/// </summary>
/// <remarks>
/// A reading is suspect when it is more than <see cref="SensorPlausibilityOptions.MaxJump"/> away from the sensor's
/// reference. A suspect value becomes good once the source sends a different report (a new <c>LastUpdated</c>) close
/// to it: a real change is reported again, a stuck glitch is not.
/// </remarks>
internal sealed class SensorPlausibility
{
    private readonly Lock _lock = new();
    private readonly Dictionary<SensorId, Good> _good = [];
    private readonly Dictionary<SensorId, Suspect> _suspects = [];

    /// <summary>Whether the reading has a number but no recent good value to compare it with.</summary>
    public bool NeedsReference(SensorReading reading, DateTimeOffset now, SensorPlausibilityOptions settings)
    {
        lock (_lock)
        {
            return IsUsable(reading) && ReferenceOf(reading.Id, now, settings) is null;
        }
    }

    /// <summary>Sets the reference from outside, e.g. from the sensor's history.</summary>
    public void Seed(SensorId id, double value, DateTimeOffset now)
    {
        lock (_lock)
        {
            _good[id] = new Good(value, now);
        }
    }

    /// <summary>
    /// Whether the reading is a suspect report not seen before, and so worth reading again. Records it, so the same
    /// report is re-read once, whoever reads it.
    /// </summary>
    public bool TryBeginReRead(SensorReading reading, DateTimeOffset now, SensorPlausibilityOptions settings)
    {
        lock (_lock)
        {
            if (!IsSuspect(reading, now, settings)
                || (_suspects.TryGetValue(reading.Id, out var seen) && seen.LastUpdated == reading.LastUpdated))
            {
                return false;
            }

            _suspects.TryAdd(reading.Id, new Suspect(reading.NumericValue!.Value, reading.LastUpdated));
            return true;
        }
    }

    /// <summary>
    /// The reading to hand out: a plausible one as it is (and remembered as good), a suspect one replaced by the last
    /// good value while that is no older than <see cref="SensorPlausibilityOptions.HoldMinutes"/>, else Unavailable.
    /// </summary>
    public SensorReading Settle(SensorReading reading, DateTimeOffset now, SensorPlausibilityOptions settings)
    {
        lock (_lock)
        {
            if (!IsUsable(reading))
            {
                return reading;
            }

            if (!IsSuspect(reading, now, settings))
            {
                _good[reading.Id] = new Good(reading.NumericValue!.Value, now);
                _suspects.Remove(reading.Id);
                return reading;
            }

            _suspects.TryAdd(reading.Id, new Suspect(reading.NumericValue!.Value, reading.LastUpdated));
            var good = _good[reading.Id];
            return now - good.SeenAt <= TimeSpan.FromMinutes(settings.HoldMinutes)
                ? reading with
                {
                    RawValue = good.Value.ToString(CultureInfo.InvariantCulture),
                    NumericValue = good.Value,
                    Estimated = true,
                }
                : reading with { RawValue = null, NumericValue = null, Status = SensorStatus.Unavailable };
        }
    }

    private static bool IsUsable(SensorReading reading) =>
        reading.Status == SensorStatus.Ok && reading.NumericValue is not null;

    private bool IsSuspect(SensorReading reading, DateTimeOffset now, SensorPlausibilityOptions settings)
    {
        if (!IsUsable(reading) || ReferenceOf(reading.Id, now, settings) is not { } reference)
        {
            return false;
        }

        var value = reading.NumericValue!.Value;
        if (Math.Abs(value - reference) <= settings.MaxJump)
        {
            return false;
        }

        var confirmed = _suspects.TryGetValue(reading.Id, out var earlier)
            && earlier.LastUpdated != reading.LastUpdated
            && Math.Abs(value - earlier.Value) <= settings.MaxJump;
        return !confirmed;
    }

    private double? ReferenceOf(SensorId id, DateTimeOffset now, SensorPlausibilityOptions settings) =>
        _good.TryGetValue(id, out var good) && now - good.SeenAt <= TimeSpan.FromHours(settings.ReferenceHours)
            ? good.Value
            : null;

    private sealed record Good(double Value, DateTimeOffset SeenAt);

    private sealed record Suspect(double Value, DateTimeOffset LastUpdated);
}
