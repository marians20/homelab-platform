using RabbitMqAdapter;

namespace Messaging.Sensors;

/// <summary>Publishes sensor messages to <see cref="SensorTopics.Exchange"/> with the right routing key.</summary>
public static class SensorMessagePublisherExtensions
{
    /// <summary>Publishes <paramref name="message"/> with routing key <c>reading.{SensorId}</c>.</summary>
    /// <param name="publisher">The publisher.</param>
    /// <param name="message">The reading.</param>
    /// <param name="cancellationToken">Cancels the publish.</param>
    /// <returns>A task that completes when the broker has confirmed the message.</returns>
    public static Task PublishSensorReadingAsync(this IMessagePublisher publisher, SensorReadingMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return publisher.PublishAsync(SensorTopics.Exchange, SensorTopics.Reading(message.SensorId), message, cancellationToken);
    }

    /// <summary>Publishes <paramref name="message"/> with routing key <c>status.{SensorId}</c>.</summary>
    /// <param name="publisher">The publisher.</param>
    /// <param name="message">The status change.</param>
    /// <param name="cancellationToken">Cancels the publish.</param>
    /// <returns>A task that completes when the broker has confirmed the message.</returns>
    public static Task PublishSensorStatusChangedAsync(this IMessagePublisher publisher, SensorStatusChangedMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        return publisher.PublishAsync(SensorTopics.Exchange, SensorTopics.StatusChanged(message.SensorId), message, cancellationToken);
    }
}
