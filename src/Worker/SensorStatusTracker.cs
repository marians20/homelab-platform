using Messaging.Sensors;

namespace Worker;

/// <summary>
/// Remembers each sensor's last published status, to tell when it changes. Kept in memory: after a restart the
/// first reading of each sensor is the new baseline, not a change.
/// </summary>
internal sealed class SensorStatusTracker
{
    private readonly Dictionary<string, SensorState> _lastPublished = new(StringComparer.Ordinal);

    /// <summary>The change from the last remembered status, or <see langword="null"/> for a first reading or no change.</summary>
    public SensorStatusChangedMessage? ChangeFrom(SensorReadingMessage reading) =>
        _lastPublished.TryGetValue(reading.SensorId, out var previous) && previous != reading.Status
            ? new SensorStatusChangedMessage(reading.SensorId, previous, reading.Status, reading.LastChanged)
            : null;

    /// <summary>Call once the reading (and its change, if any) has been published, so a failed publish is retried.</summary>
    public void Remember(SensorReadingMessage reading) => _lastPublished[reading.SensorId] = reading.Status;
}
