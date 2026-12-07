using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace RabbitMqAdapter;

/// <summary>
/// Turns one delivery into a handler call. A message that cannot be read goes to the DLQ; a readable one is handed
/// to the consumer's <see cref="IDeliveryStrategy"/>, which runs the handler and decides the outcome.
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
/// <typeparam name="THandler">The handler that receives it.</typeparam>
internal sealed class MessageDispatcher<TMessage, THandler>(IServiceScopeFactory scopes, ILogger<MessageDispatcher<TMessage, THandler>> logger)
    where THandler : IMessageHandler<TMessage>
{
    public async Task<DeliveryOutcome> DispatchAsync(DeliveredMessage delivered, IDeliveryStrategy strategy, CancellationToken cancellationToken)
    {
        var context = delivered.Context;

        TMessage? message;
        try
        {
            message = MessageSerializer.Deserialize<TMessage>(delivered.Body);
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

        return await strategy.HandleAsync(delivered, ct => handler.HandleAsync(message, context, ct), cancellationToken);
    }
}
