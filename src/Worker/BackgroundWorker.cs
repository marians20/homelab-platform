using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using RabbitMqAdapter;
using SensorCatalog;
using Worker.Mappers;

namespace Worker;

/// <summary>
/// Periodically reads the enabled sensors of the catalog through <see cref="ISensorReader"/>, logs them, and publishes a
/// <see cref="SensorReadingMessage"/> per reading plus a <see cref="SensorStatusChangedMessage"/> when a sensor's
/// status changes.
/// </summary>
public class BackgroundWorker(
    ISensorReader sensorReader,
    ISensorCatalog sensorCatalog,
    IDeviceCatalog deviceCatalog,
    HealthCheckService healthChecks,
    IMessagePublisher publisher,
    IOptions<SensorPollingOptions> options,
    ILogger<BackgroundWorker> logger) : BackgroundService
{
    private readonly SensorStatusTracker _statuses = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await LogHealthAsync(stoppingToken);

        var settings = options.Value;
        if (settings.ListDevicesOnStartup)
        {
            await LogDevicesAsync(stoppingToken);
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.IntervalSeconds));
        do
        {
            await PollAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task PollAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Read every time, so sensors discovered or disabled since the last poll are picked up.
            var sensors = await sensorCatalog.GetPolledSensorIdsAsync(stoppingToken);
            if (sensors.Count == 0)
            {
                logger.LogWarning("No sensors to poll: the catalog has no enabled sensors. Run discovery or enable some.");
                return;
            }

            foreach (var reading in await sensorReader.GetManyAsync(sensors, stoppingToken))
            {
                logger.LogInformation(
                    "Sensor {SensorId} = {Value} {Unit} ({Status}{Estimated}, changed {LastChanged:u})",
                    reading.Id,
                    reading.RawValue,
                    reading.Unit,
                    reading.Status,
                    reading.Estimated ? ", estimated" : string.Empty,
                    reading.LastChanged);

                await PublishAsync(reading.ToMessage(), stoppingToken);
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
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // Most likely the database is unreachable. Keep polling rather than stop the host.
            logger.LogError(ex, "Sensor poll failed, will retry next interval.");
        }
    }

    private async Task LogDevicesAsync(CancellationToken stoppingToken)
    {
        try
        {
            var devices = await deviceCatalog.ListDevicesAsync(stoppingToken);
            logger.LogInformation("Home Assistant has {Count} devices", devices.Count);

            foreach (var device in devices)
            {
                logger.LogInformation(
                    "Device {Name} ({Manufacturer} {Model}) in {Area}",
                    device.Name,
                    device.Manufacturer ?? "?",
                    device.Model ?? "?",
                    device.Area ?? "no area");

                foreach (var entity in device.Entities)
                {
                    logger.LogInformation(
                        "    {EntityId} = {State} {Unit} [{DeviceClass}] {Name}",
                        entity.EntityId,
                        entity.State,
                        entity.Unit,
                        entity.DeviceClass,
                        entity.Name);
                }
            }
        }
        catch (SensorReadException ex)
        {
            logger.LogError(ex, "Listing Home Assistant devices failed ({Failure}): {Message}", ex.Failure, ex.Message);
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
                name,
                entry.Status,
                entry.Description);
        }
    }

    private async Task PublishAsync(SensorReadingMessage reading, CancellationToken stoppingToken)
    {
        var change = _statuses.ChangeFrom(reading);
        try
        {
            await publisher.PublishSensorReadingAsync(reading, stoppingToken);
            if (change is not null)
            {
                await publisher.PublishSensorStatusChangedAsync(change, stoppingToken);
            }

            _statuses.Remember(reading);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // The broker is unreachable even after the publisher's retries. Readings are periodic, so carry on;
            // an unpublished status change is published with the next reading.
            logger.LogWarning(ex, "Publishing sensor {SensorId} failed.", reading.SensorId);
        }
    }
}
