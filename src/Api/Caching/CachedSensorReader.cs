using Api.Mappers;
using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;

namespace Api.Caching;

/// <summary>
/// Serves current readings from <see cref="SensorReadingCache"/>, which the Worker's messages keep filled. Only the
/// sensors missing from it are read from Home Assistant, in one batch, and cached. History is never cached.
/// </summary>
public sealed class CachedSensorReader(ISensorReader inner, SensorReadingCache cache) : ISensorReader
{
    /// <inheritdoc />
    public async Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
        (await GetManyAsync([id], cancellationToken))[0];

    /// <inheritdoc />
    /// <remarks>Readings come back in no particular order.</remarks>
    public async Task<IReadOnlyList<SensorReading>> GetManyAsync(
        IEnumerable<SensorId> ids,
        CancellationToken cancellationToken = default)
    {
        var wanted = ids.Distinct().ToList();
        var cached = await Task.WhenAll(wanted.Select(id => cache.FindAsync(id.Value, cancellationToken).AsTask()));

        var readings = cached.OfType<SensorReadingMessage>().Select(m => m.ToReading()).ToList();
        var missing = wanted.Where((_, i) => cached[i] is null).ToList();
        if (missing.Count == 0)
        {
            return readings;
        }

        foreach (var reading in await inner.GetManyAsync(missing, cancellationToken))
        {
            await cache.SetAsync(reading.ToMessage(), cancellationToken);
            readings.Add(reading);
        }

        return readings;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default) =>
        inner.GetHistoryAsync(id, from, to, cancellationToken);
}
