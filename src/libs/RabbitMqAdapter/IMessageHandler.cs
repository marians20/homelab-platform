namespace RabbitMqAdapter;

/// <summary>Handles messages of one type taken from a queue. Register it with <c>AddRabbitMqConsumer</c>.</summary>
/// <typeparam name="TMessage">The message type.</typeparam>
public interface IMessageHandler<in TMessage>
{
    /// <summary>
    /// Handles one message. Returning acknowledges it; throwing sends it to the queue's dead-letter queue.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="context">Delivery details.</param>
    /// <param name="cancellationToken">Cancelled when the application stops.</param>
    /// <returns>A task that completes when the message has been handled.</returns>
    Task HandleAsync(TMessage message, MessageContext context, CancellationToken cancellationToken);
}

/// <summary>Delivery details of a consumed message.</summary>
/// <param name="MessageId">The message id the publisher set, if any.</param>
/// <param name="RoutingKey">The routing key the message was published with.</param>
/// <param name="Redelivered">Whether the broker delivered this message before.</param>
public sealed record MessageContext(string? MessageId, string RoutingKey, bool Redelivered);
