using HomeAssistantBridge.Abstractions;
using SensorCatalog;

namespace Worker.Sensors;

/// <summary>
/// Publishes the polled sensors' readings as Home Assistant pushes them, within a second of a change. Watches the
/// catalog's enabled sensors, and starts again with the new list when it changes. The poller stays as a safety net
/// for changes missed while the connection was down.
/// </summary>
internal sealed class SensorWatcher(
    ISensorReadingStream stream,
    ISensorCatalog catalog,
    SensorReadingPublisher publisher,
    TimeProvider time,
    ILogger<SensorWatcher> logger) : BackgroundService
{
    /// <summary>How often the list of sensors to watch is checked for changes.</summary>
    internal static readonly TimeSpan ListCheckInterval = TimeSpan.FromMinutes(1);

    /// <summary>The wait before watching again after the connection dropped, for instance while Home Assistant restarts.</summary>
    internal static readonly TimeSpan RetryAfterDrop = TimeSpan.FromSeconds(15);

    /// <summary>The wait after any other failure, such as an unmapped sensor, which is unlikely to fix itself sooner.</summary>
    internal static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var retryAfter = ListCheckInterval;
            try
            {
                var sensors = await catalog.GetPolledSensorIdsAsync(stoppingToken);
                if (sensors.Count > 0)
                {
                    await WatchAsync(sensors, stoppingToken);
                    continue;
                }
            }
            catch (SensorReadException ex) when (ex.IsTransient)
            {
                logger.SensorWatchDropped(RetryAfterDrop, ex.Message);
                retryAfter = RetryAfterDrop;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.SensorWatchFailed(ex, RetryAfterFailure);
                retryAfter = RetryAfterFailure;
            }

            await Task.Delay(retryAfter, time, stoppingToken);
        }
    }

    /// <summary>Publishes pushed readings until the list of sensors changes (returns) or watching fails (throws).</summary>
    private async Task WatchAsync(IReadOnlyList<SensorId> sensors, CancellationToken stoppingToken)
    {
        using var listChanged = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var checking = CancelWhenListChangesAsync(sensors, listChanged);
        try
        {
            logger.WatchingSensors(sensors.Count);
            await foreach (var reading in stream.WatchAsync(sensors, listChanged.Token))
            {
                await publisher.PublishAsync([reading], stoppingToken);
            }
        }
        catch (OperationCanceledException) when (listChanged.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
        {
            logger.WatchedSensorsChanged();
        }
        finally
        {
            await listChanged.CancelAsync();
            await checking;
        }
    }

    private async Task CancelWhenListChangesAsync(IReadOnlyList<SensorId> watched, CancellationTokenSource watch)
    {
        var expected = watched.ToHashSet();
        using var timer = new PeriodicTimer(ListCheckInterval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(watch.Token))
            {
                try
                {
                    if (!expected.SetEquals(await catalog.GetPolledSensorIdsAsync(watch.Token)))
                    {
                        await watch.CancelAsync();
                        return;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The database may be down for a moment; keep watching the list we have.
                    logger.WatchedSensorsUnchecked(ex.Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Watching ended.
        }
    }
}
