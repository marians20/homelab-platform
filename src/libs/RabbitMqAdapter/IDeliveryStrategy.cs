using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <summary>What to tell the broker about a delivered message.</summary>
public enum DeliveryOutcome
{
    /// <summary>Done with it: remove it from the queue.</summary>
    Ack,

    /// <summary>Cannot be handled: move it to the DLQ.</summary>
    DeadLetter,

    /// <summary>Interrupted by shutdown: put it back for the next consumer.</summary>
    Requeue,
}

/// <summary>A message as it came from the broker, already readable as <see cref="MessageContext"/>.</summary>
/// <param name="Body">The raw body.</param>
/// <param name="Properties">The AMQP properties, headers included.</param>
/// <param name="Context">The delivery details the handler receives.</param>
public sealed record DeliveredMessage(ReadOnlyMemory<byte> Body, IReadOnlyBasicProperties Properties, MessageContext Context);

/// <summary>
/// Decides how one consumer runs its handler and what happens to a message when the handler fails.
/// One instance serves one consumer, and deliveries reach it one at a time.
/// </summary>
/// <remarks>
/// The default sends a failed message straight to the DLQ. <c>RabbitMqAdapter.Reliability</c> adds delayed
/// retries and a circuit breaker.
/// </remarks>
public interface IDeliveryStrategy
{
    /// <summary>
    /// Called once the consumer's channel is open and its queues are declared, before the first delivery, and
    /// again if the consumer has to reopen its channel. Declare any extra queues the strategy needs here.
    /// </summary>
    /// <param name="channel">The consumer's channel. It has publisher confirms enabled.</param>
    /// <param name="subscription">The consumer's exchange, queue and binding.</param>
    /// <param name="cancellationToken">Cancelled when the application stops.</param>
    /// <returns>A task that completes when the strategy is ready.</returns>
    Task InitializeAsync(IChannel channel, MessageSubscription subscription, CancellationToken cancellationToken);

    /// <summary>Runs <paramref name="handle"/> for a readable message and decides its outcome.</summary>
    /// <param name="message">The delivered message.</param>
    /// <param name="handle">Calls the consumer's handler. It throws when the handler fails.</param>
    /// <param name="cancellationToken">Cancelled when the application stops.</param>
    /// <returns>What to tell the broker.</returns>
    Task<DeliveryOutcome> HandleAsync(DeliveredMessage message, Func<CancellationToken, Task> handle, CancellationToken cancellationToken);
}
