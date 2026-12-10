using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Options;

namespace Worker.Sensors;

/// <summary>
/// The <see cref="ISensorReader"/> the Worker's other services get, such as the heating controller. It serves the
/// poller's last readings, and reads from Home Assistant only the sensors the poller did not read within two poll
/// intervals, in one batch. History always comes from Home Assistant.
/// </summary>
internal sealed class PolledSensorReader(
    ISensorReader homeAssistant,
    LatestSensorReadings latest,
    IOptions<SensorPollingOptions> options) : ISensorReader
{
    /// <summary>The key the reader that goes to Home Assistant is registered under. The poller uses it.</summary>
    public const string HomeAssistantKey = "home-assistant";

    private readonly TimeSpan _maxAge = TimeSpan.FromSeconds(2 * options.Value.IntervalSeconds);

    /// <inheritdoc />
    public async Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
        (await GetManyAsync([id], cancellationToken))[0];

    /// <inheritdoc />
    /// <remarks>Readings come back in no particular order.</remarks>
    public async Task<IReadOnlyList<SensorReading>> GetManyAsync(
        IEnumerable<SensorId> ids,
        CancellationToken cancellationToken = default)
    {
        var readings = new List<SensorReading>();
        var missing = new List<SensorId>();
        foreach (var id in ids.Distinct())
        {
            if (latest.Find(id, _maxAge) is { } reading)
            {
                readings.Add(reading);
            }
            else
            {
                missing.Add(id);
            }
        }

        if (missing.Count > 0)
        {
            readings.AddRange(await homeAssistant.GetManyAsync(missing, cancellationToken));
        }

        return readings;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default) =>
        homeAssistant.GetHistoryAsync(id, from, to, cancellationToken);
}
