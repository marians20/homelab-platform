using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <summary>Acknowledges a handled message and sends a failed one straight to the DLQ. No retries.</summary>
internal sealed class DefaultDeliveryStrategy(ILogger<DefaultDeliveryStrategy> logger) : IDeliveryStrategy
{
    public Task InitializeAsync(IChannel channel, MessageSubscription subscription, CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task<DeliveryOutcome> HandleAsync(DeliveredMessage message, Func<CancellationToken, Task> handle, CancellationToken cancellationToken)
    {
        try
        {
            await handle(cancellationToken);
            return DeliveryOutcome.Ack;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return DeliveryOutcome.Requeue;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Handling message {MessageId} ({RoutingKey}) failed; sending it to the DLQ.", message.Context.MessageId, message.Context.RoutingKey);
            return DeliveryOutcome.DeadLetter;
        }
    }
}
