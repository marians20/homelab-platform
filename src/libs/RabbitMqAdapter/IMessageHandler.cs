namespace RabbitMqAdapter;

/// <summary>Handles messages of one type taken from a queue. Register it with <c>AddRabbitMqConsumer</c>.</summary>
/// <typeparam name="TMessage">The message type.</typeparam>
public interface IMessageHandler<in TMessage>
{
    /// <summary>
    /// Handles one message. Returning acknowledges it. Throwing hands it to the consumer's
    /// <see cref="IDeliveryStrategy"/>: by default it goes to the queue's DLQ.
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
/// <param name="Attempt">Which attempt this is, starting at 1. Higher only when a retry policy republished it.</param>
public sealed record MessageContext(string? MessageId, string RoutingKey, bool Redelivered, int Attempt = 1);
