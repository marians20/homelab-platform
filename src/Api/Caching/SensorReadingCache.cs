using Messaging.Sensors;
using Microsoft.Extensions.Caching.Hybrid;

namespace Api.Caching;

/// <summary>
/// The last reading of each sensor, in memory and, when Redis is configured, in Redis too, so it survives an Api
/// restart.
/// </summary>
public sealed class SensorReadingCache(HybridCache cache)
{
    /// <summary>
    /// How long a reading is served. The Worker publishes a sensor when it changes, and every sensor at each 5-minute
    /// poll, so a reading older than two polls means the Worker has stopped, and Home Assistant is asked instead.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private static readonly HybridCacheEntryOptions Write = new()
    {
        Expiration = Lifetime,
        LocalCacheExpiration = Lifetime,
    };

    // A lookup that finds nothing must not store the null it returns.
    private static readonly HybridCacheEntryOptions LookupOnly = new()
    {
        Flags = HybridCacheEntryFlags.DisableLocalCacheWrite | HybridCacheEntryFlags.DisableDistributedCacheWrite,
    };

    /// <summary>Stores a sensor's latest reading, replacing the one before.</summary>
    /// <param name="reading">The reading.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the reading is stored.</returns>
    public ValueTask SetAsync(SensorReadingMessage reading, CancellationToken cancellationToken = default) =>
        cache.SetAsync(Key(reading.SensorId), reading, Write, cancellationToken: cancellationToken);

    /// <summary>Finds a sensor's latest reading.</summary>
    /// <param name="sensorId">The logical sensor id.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The reading, or <see langword="null"/> when none is cached or it has expired.</returns>
    public ValueTask<SensorReadingMessage?> FindAsync(string sensorId, CancellationToken cancellationToken = default) =>
        cache.GetOrCreateAsync(
            Key(sensorId),
            _ => ValueTask.FromResult<SensorReadingMessage?>(null),
            LookupOnly,
            cancellationToken: cancellationToken);

    private static string Key(string sensorId) => $"sensor-reading:{sensorId}";
}
