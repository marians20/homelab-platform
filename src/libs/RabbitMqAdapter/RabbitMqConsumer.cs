using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace RabbitMqAdapter;

/// <summary>
/// Reads one queue for the lifetime of the application and hands each message to <typeparamref name="THandler"/>.
/// If the broker is down at startup it keeps trying; after that the client recovers the consumer itself.
/// </summary>
/// <typeparam name="TMessage">The message type.</typeparam>
/// <typeparam name="THandler">The handler that receives it.</typeparam>
internal sealed class RabbitMqConsumer<TMessage, THandler>(
    RabbitMqConnection connection,
    MessageSubscription subscription,
    MessageDispatcher<TMessage, THandler> dispatcher,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqConsumer<TMessage, THandler>> logger) : BackgroundService
    where THandler : IMessageHandler<TMessage>
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var channel = await OpenChannelAsync(stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(channel, delivery, stoppingToken);
            await channel.BasicConsumeAsync(subscription.Queue, autoAck: false, consumer, stoppingToken);

            logger.LogInformation("Consuming {Queue} ({Exchange} {RoutingKey}).", subscription.Queue, subscription.Exchange, subscription.RoutingKey);
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task<IChannel> OpenChannelAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            IChannel? channel = null;
            try
            {
                channel = await (await connection.GetAsync(stoppingToken)).CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.BasicQosAsync(prefetchSize: 0, subscription.PrefetchCount, global: false, stoppingToken);
                await Topology.DeclareConsumerQueueAsync(channel, subscription, stoppingToken);
                return channel;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                if (channel is not null)
                {
                    await channel.DisposeAsync();
                }

                logger.LogWarning(ex, "Cannot start consuming {Queue}; retrying in {Seconds} s.", subscription.Queue, options.Value.ConnectRetrySeconds);
                await Task.Delay(TimeSpan.FromSeconds(options.Value.ConnectRetrySeconds), stoppingToken);
            }
        }
    }

    private async Task OnReceivedAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        var context = new MessageContext(delivery.BasicProperties.MessageId, delivery.RoutingKey, delivery.Redelivered);
        var outcome = await dispatcher.DispatchAsync(delivery.Body, context, stoppingToken);

        // Not the stopping token: the broker must still hear the outcome while the app shuts down.
        switch (outcome)
        {
            case DeliveryOutcome.Ack:
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
                break;
            case DeliveryOutcome.DeadLetter:
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);
                break;
            default:
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, CancellationToken.None);
                break;
        }
    }
}
