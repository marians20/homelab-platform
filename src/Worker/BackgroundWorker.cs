using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Worker;

/// <summary>Periodically reads the configured sensors through <see cref="ISensorReader"/> and logs them.</summary>
public class BackgroundWorker(
    ISensorReader sensorReader,
    HealthCheckService healthChecks,
    IOptions<SensorPollingOptions> options,
    ILogger<BackgroundWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await LogHealthAsync(stoppingToken);

        var settings = options.Value;
        if (settings.Sensors.Count == 0)
        {
            logger.LogWarning(
                "No sensors to poll. Add logical sensor ids to {Section}:Sensors (and map them under HomeAssistant:Sensors).",
                SensorPollingOptions.SectionName);
            return;
        }

        var sensors = settings.Sensors.Select(s => new SensorId(s)).ToList();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.IntervalSeconds));
        do
        {
            await PollAsync(sensors, stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task PollAsync(IReadOnlyList<SensorId> sensors, CancellationToken stoppingToken)
    {
        try
        {
            foreach (var reading in await sensorReader.GetManyAsync(sensors, stoppingToken))
            {
                logger.LogInformation(
                    "Sensor {SensorId} = {Value} {Unit} ({Status}, changed {LastChanged:u})",
                    reading.Id, reading.RawValue, reading.Unit, reading.Status, reading.LastChanged);
            }
        }
        catch (SensorReadException ex) when (ex.IsTransient)
        {
            logger.LogWarning("Sensor poll failed, will retry next interval: {Message}", ex.Message);
        }
        catch (SensorReadException ex)
        {
            // Configuration problem (bad token, unmapped or unknown sensor): keep running, but make it loud.
            logger.LogError(ex, "Sensor poll failed ({Failure}): {Message}", ex.Failure, ex.Message);
        }
    }

    private async Task LogHealthAsync(CancellationToken stoppingToken)
    {
        var report = await healthChecks.CheckHealthAsync(stoppingToken);
        foreach (var (name, entry) in report.Entries)
        {
            logger.Log(
                entry.Status == HealthStatus.Healthy ? LogLevel.Information : LogLevel.Error,
                "Health check {Name}: {Status} - {Description}",
                name, entry.Status, entry.Description);
        }
    }
}
