using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge;

/// <summary>
/// <see cref="ISensorReader"/> that catches implausible readings, such as a thermometer that glitches to 0 °C, and
/// replaces them. See <see cref="SensorPlausibility"/> for the rules.
/// </summary>
/// <remarks>
/// A sensor read for the first time, or not read for <see cref="SensorPlausibilityOptions.ReferenceHours"/>, is
/// compared with the median of its Home Assistant history over that period. A new suspect report is re-read once:
/// Home Assistant is asked to refresh the sensor, and after <see cref="SensorPlausibilityOptions.ReReadDelaySeconds"/>
/// the suspect sensors are read again. History is passed through unchanged.
/// </remarks>
internal sealed class PlausibleSensorReader(
    HomeAssistantSensorReader inner,
    SensorPlausibility plausibility,
    IOptionsMonitor<SensorPlausibilityOptions> options,
    TimeProvider time,
    ILogger<PlausibleSensorReader> logger) : ISensorReader
{
    /// <inheritdoc />
    public async Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default)
    {
        var reading = await inner.GetAsync(id, cancellationToken);
        return (await CheckAsync([reading], cancellationToken))[0];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SensorReading>> GetManyAsync(
        IEnumerable<SensorId> ids,
        CancellationToken cancellationToken = default)
    {
        var readings = await inner.GetManyAsync(ids, cancellationToken);
        return await CheckAsync(readings, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default) =>
        inner.GetHistoryAsync(id, from, to, cancellationToken);

    private static double? Median(IReadOnlyList<HistoryPoint> points)
    {
        var values = points.Where(p => p.Status == SensorStatus.Ok && p.NumericValue is not null)
            .Select(p => p.NumericValue!.Value)
            .Order()
            .ToList();
        if (values.Count == 0)
        {
            return null;
        }

        var middle = values.Count / 2;
        return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
    }

    private async Task<IReadOnlyList<SensorReading>> CheckAsync(
        IReadOnlyList<SensorReading> readings,
        CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        if (!settings.Enabled)
        {
            return readings;
        }

        await SeedReferencesAsync(readings, settings, cancellationToken);

        var suspects = readings
            .Where(r => plausibility.TryBeginReRead(r, time.GetUtcNow(), settings))
            .ToDictionary(r => r.Id, r => r.RawValue);
        if (suspects.Count > 0)
        {
            readings = await ReReadAsync(readings, [.. suspects.Keys], settings, cancellationToken);
        }

        var now = time.GetUtcNow();
        var settled = readings.Select(r => plausibility.Settle(r, now, settings)).ToList();
        foreach (var reading in settled.Where(r => suspects.ContainsKey(r.Id)).DistinctBy(r => r.Id))
        {
            if (reading.Estimated)
            {
                logger.LogWarning(
                    "Sensor {SensorId} reported {Value}, implausible even after a re-read; using its last good value {Estimate} instead",
                    reading.Id,
                    suspects[reading.Id],
                    reading.RawValue);
            }
            else if (reading.Status != SensorStatus.Ok)
            {
                logger.LogWarning(
                    "Sensor {SensorId} reported {Value}, implausible even after a re-read, and has no recent good value; treating it as unavailable",
                    reading.Id,
                    suspects[reading.Id]);
            }
            else
            {
                logger.LogInformation(
                    "Sensor {SensorId} reported {Value}, which looked implausible; re-read as {ReRead}",
                    reading.Id,
                    suspects[reading.Id],
                    reading.RawValue);
            }
        }

        return settled;
    }

    /// <summary>Gives sensors without a recent good value the median of their history as reference.</summary>
    private async Task SeedReferencesAsync(
        IReadOnlyList<SensorReading> readings,
        SensorPlausibilityOptions settings,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var ids = readings.Where(r => plausibility.NeedsReference(r, now, settings)).Select(r => r.Id).Distinct().ToList();
        await Task.WhenAll(ids.Select(async id =>
        {
            try
            {
                var history = await inner.GetHistoryAsync(id, now.AddHours(-settings.ReferenceHours), now, cancellationToken);
                if (Median(history) is { } median)
                {
                    plausibility.Seed(id, median, now);
                }
            }
            catch (SensorReadException ex)
            {
                // Without a reference the reading is taken as it is.
                logger.LogDebug("History of sensor {SensorId} could not be read: {Message}", id, ex.Message);
            }
        }));
    }

    /// <summary>Asks Home Assistant to refresh the suspects, waits, and reads them again.</summary>
    private async Task<IReadOnlyList<SensorReading>> ReReadAsync(
        IReadOnlyList<SensorReading> readings,
        IReadOnlyList<SensorId> suspects,
        SensorPlausibilityOptions settings,
        CancellationToken cancellationToken)
    {
        await Task.WhenAll(suspects.Select(async id =>
        {
            try
            {
                await inner.RefreshAsync(id, cancellationToken);
            }
            catch (SensorReadException ex)
            {
                logger.LogDebug("Sensor {SensorId} could not be refreshed: {Message}", id, ex.Message);
            }
        }));

        await Task.Delay(TimeSpan.FromSeconds(settings.ReReadDelaySeconds), time, cancellationToken);

        try
        {
            var again = (await inner.GetManyAsync(suspects, cancellationToken)).ToDictionary(r => r.Id);
            return readings.Select(r => again.GetValueOrDefault(r.Id, r)).ToList();
        }
        catch (SensorReadException ex)
        {
            logger.LogDebug("Suspect sensors could not be read again: {Message}", ex.Message);
            return readings;
        }
    }
}
