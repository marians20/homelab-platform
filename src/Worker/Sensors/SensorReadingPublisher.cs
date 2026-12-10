using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using RabbitMqAdapter;
using Worker.Mappers;

namespace Worker.Sensors;

/// <summary>
/// Hands on every sensor reading the Worker gets, polled or pushed: keeps it in <see cref="LatestSensorReadings"/> and
/// publishes a <see cref="SensorReadingMessage"/>, plus a <see cref="SensorStatusChangedMessage"/> when the sensor's
/// status changed.
/// </summary>
internal sealed class SensorReadingPublisher(
    LatestSensorReadings latest,
    IMessagePublisher publisher,
    ILogger<SensorReadingPublisher> logger)
{
    private readonly SensorStatusTracker _statuses = new();

    // The poller and the watcher both publish; one at a time keeps status changes in order.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    public async Task PublishAsync(IReadOnlyList<SensorReading> readings, CancellationToken cancellationToken)
    {
        latest.Remember(readings);

        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            foreach (var reading in readings)
            {
                logger.SensorRead(
                    reading.Id,
                    reading.RawValue,
                    reading.Unit,
                    reading.Status,
                    reading.Estimated ? ", estimated" : string.Empty,
                    reading.LastChanged);

                await PublishAsync(reading.ToMessage(), cancellationToken);
            }
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    private async Task PublishAsync(SensorReadingMessage reading, CancellationToken cancellationToken)
    {
        var change = _statuses.ChangeFrom(reading);
        try
        {
            await publisher.PublishSensorReadingAsync(reading, cancellationToken);
            if (change is not null)
            {
                await publisher.PublishSensorStatusChangedAsync(change, cancellationToken);
            }

            _statuses.Remember(reading);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The broker is unreachable even after the publisher's retries. Readings come again, so carry on;
            // an unpublished status change is published with the next reading.
            logger.PublishingSensorFailed(ex, reading.SensorId);
        }
    }
}
