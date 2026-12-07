namespace RabbitMqAdapter;

/// <summary>Publishes messages to a RabbitMQ topic exchange.</summary>
public interface IMessagePublisher
{
    /// <summary>
    /// Serializes <paramref name="message"/> as JSON and publishes it as a persistent message. The exchange is
    /// declared (durable, topic) on first use. The call returns once the broker has confirmed the message.
    /// </summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="exchange">The exchange to publish to.</param>
    /// <param name="routingKey">The routing key, e.g. <c>sensor.living-room.temperature</c>.</param>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Cancels the publish.</param>
    /// <returns>A task that completes when the broker has confirmed the message.</returns>
    /// <exception cref="RabbitMQ.Client.Exceptions.BrokerUnreachableException">The broker cannot be reached.</exception>
    /// <exception cref="RabbitMQ.Client.Exceptions.PublishException">The broker refused the message.</exception>
    Task PublishAsync<TMessage>(string exchange, string routingKey, TMessage message, CancellationToken cancellationToken = default);
}
