using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <summary>
/// Declares exchanges and queues. Every exchange is a durable topic exchange. Every consumer queue is durable and
/// has its own dead-letter queue, <c>{queue}.dead-letter</c>, reached through the default exchange.
/// </summary>
/// <remarks>
/// Declarations are idempotent, but RabbitMQ refuses to redeclare a queue with different arguments. To change a
/// queue's settings, delete the queue first.
/// </remarks>
internal static class Topology
{
    public static string DeadLetterQueue(string queue) => $"{queue}.dead-letter";

    public static Task DeclareExchangeAsync(IChannel channel, string exchange, CancellationToken cancellationToken) =>
        channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: cancellationToken);

    public static async Task DeclareConsumerQueueAsync(IChannel channel, MessageSubscription subscription, CancellationToken cancellationToken)
    {
        var deadLetterQueue = DeadLetterQueue(subscription.Queue);

        await DeclareExchangeAsync(channel, subscription.Exchange, cancellationToken);
        await channel.QueueDeclareAsync(
            deadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            subscription.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = string.Empty,
                ["x-dead-letter-routing-key"] = deadLetterQueue,
            },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(subscription.Queue, subscription.Exchange, subscription.RoutingKey, cancellationToken: cancellationToken);
    }
}
