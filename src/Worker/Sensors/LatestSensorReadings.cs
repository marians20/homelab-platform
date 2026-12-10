using System.Collections.Concurrent;
using HomeAssistantBridge.Abstractions;

namespace Worker.Sensors;

/// <summary>The last reading of each sensor the poller read, and when it was read.</summary>
internal sealed class LatestSensorReadings(TimeProvider time)
{
    private readonly ConcurrentDictionary<SensorId, (SensorReading Reading, DateTimeOffset ReadAt)> _readings = new();

    public void Remember(IEnumerable<SensorReading> readings)
    {
        var now = time.GetUtcNow();
        foreach (var reading in readings)
        {
            _readings[reading.Id] = (reading, now);
        }
    }

    /// <summary>Finds a sensor's last reading, if it was read no longer than <paramref name="maxAge"/> ago.</summary>
    public SensorReading? Find(SensorId id, TimeSpan maxAge) =>
        _readings.TryGetValue(id, out var entry) && time.GetUtcNow() - entry.ReadAt <= maxAge ? entry.Reading : null;
}
