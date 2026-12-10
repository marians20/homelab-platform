using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using RabbitMqAdapter;
using SensorCatalog;
using Worker.Mappers;
using Worker.Sensors;

namespace Worker;

/// <summary>
/// Periodically reads the enabled sensors of the catalog through <see cref="ISensorReader"/>, logs them, and publishes a
/// <see cref="SensorReadingMessage"/> per reading plus a <see cref="SensorStatusChangedMessage"/> when a sensor's
/// status changes. It reads Home Assistant directly, and keeps what it read in <see cref="LatestSensorReadings"/> for the
/// Worker's other services.
/// </summary>
internal sealed class BackgroundWorker(
    [FromKeyedServices(PolledSensorReader.HomeAssistantKey)] ISensorReader sensorReader,
    LatestSensorReadings latestReadings,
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
                logger.NoSensorsToPoll();
                return;
            }

            var readings = await sensorReader.GetManyAsync(sensors, stoppingToken);
            latestReadings.Remember(readings);

            foreach (var reading in readings)
            {
                logger.SensorPolled(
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
            logger.SensorPollFailedTransiently(ex.Message);
        }
        catch (SensorReadException ex)
        {
            // Configuration problem (bad token, unmapped or unknown sensor): keep running, but make it loud.
            logger.SensorPollFailed(ex, ex.Failure, ex.Message);
        }
        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
        {
            // Most likely the database is unreachable. Keep polling rather than stop the host.
            logger.SensorPollCrashed(ex);
        }
    }

    private async Task LogDevicesAsync(CancellationToken stoppingToken)
    {
        try
        {
            var devices = await deviceCatalog.ListDevicesAsync(stoppingToken);
            logger.DeviceCount(devices.Count);

            foreach (var device in devices)
            {
                logger.DeviceListed(
                    device.Name,
                    device.Manufacturer ?? "?",
                    device.Model ?? "?",
                    device.Area ?? "no area");

                foreach (var entity in device.Entities)
                {
                    logger.EntityListed(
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
            logger.ListingDevicesFailed(ex, ex.Failure, ex.Message);
        }
    }

    private async Task LogHealthAsync(CancellationToken stoppingToken)
    {
        var report = await healthChecks.CheckHealthAsync(stoppingToken);
        foreach (var (name, entry) in report.Entries)
        {
            logger.HealthCheck(
                entry.Status == HealthStatus.Healthy ? LogLevel.Information : LogLevel.Error,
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
            logger.PublishingSensorFailed(ex, reading.SensorId);
        }
    }
}
