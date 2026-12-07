using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace RabbitMqAdapter;

/// <summary>What to tell the broker about a delivered message.</summary>
internal enum DeliveryOutcome
{
    /// <summary>Handled: remove it from the queue.</summary>
    Ack,

    /// <summary>Cannot be handled: move it to the dead-letter queue.</summary>
    DeadLetter,

    /// <summary>Interrupted by shutdown: put it back for the next consumer.</summary>
    Requeue,
}

/// <summary>
/// Turns one delivery into a handler call and decides its outcome. This is the single place where a message is
/// judged, so redelivery policies can be added here later.
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
/// <typeparam name="THandler">The handler that receives it.</typeparam>
internal sealed class MessageDispatcher<TMessage, THandler>(IServiceScopeFactory scopes, ILogger<MessageDispatcher<TMessage, THandler>> logger)
    where THandler : IMessageHandler<TMessage>
{
    public async Task<DeliveryOutcome> DispatchAsync(ReadOnlyMemory<byte> body, MessageContext context, CancellationToken cancellationToken)
    {
        TMessage? message;
        try
        {
            message = MessageSerializer.Deserialize<TMessage>(body);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Message {MessageId} ({RoutingKey}) is not a valid {MessageType}; sending it to the DLQ.", context.MessageId, context.RoutingKey, typeof(TMessage).Name);
            return DeliveryOutcome.DeadLetter;
        }

        if (message is null)
        {
            logger.LogError("Message {MessageId} ({RoutingKey}) is empty; sending it to the DLQ.", context.MessageId, context.RoutingKey);
            return DeliveryOutcome.DeadLetter;
        }

        await using var scope = scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<THandler>();

        try
        {
            await handler.HandleAsync(message, context, cancellationToken);
            return DeliveryOutcome.Ack;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return DeliveryOutcome.Requeue;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Handler} failed on message {MessageId} ({RoutingKey}); sending it to the DLQ.", typeof(THandler).Name, context.MessageId, context.RoutingKey);
            return DeliveryOutcome.DeadLetter;
        }
    }
}
