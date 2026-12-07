using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client.Exceptions;

namespace RabbitMqAdapter.Tests;

/// <summary>End to end against a real broker: needs Docker.</summary>
public sealed class PublishAndConsumeTests(RabbitMqFixture broker) : IClassFixture<RabbitMqFixture>
{
    private readonly Inbox _inbox = new();

    [Fact]
    public async Task Published_message_reaches_the_handler()
    {
        var subscription = NewSubscription("sensor.#");
        using var host = await StartAsync<RecordingHandler>(subscription);

        await Publisher(host).PublishAsync(subscription.Exchange, "sensor.kitchen", new TestMessage("kitchen", 21));

        var received = await _inbox.NextAsync();
        Assert.Equal(new TestMessage("kitchen", 21), received.Message);
        Assert.Equal("sensor.kitchen", received.Context.RoutingKey);
        Assert.False(string.IsNullOrEmpty(received.Context.MessageId));
        Assert.False(received.Context.Redelivered);
    }

    [Fact]
    public async Task Only_matching_routing_keys_are_delivered()
    {
        var subscription = NewSubscription("sensor.*");
        using var host = await StartAsync<RecordingHandler>(subscription);
        var publisher = Publisher(host);

        await publisher.PublishAsync(subscription.Exchange, "device.kitchen", new TestMessage("device", 1));
        await publisher.PublishAsync(subscription.Exchange, "sensor.kitchen", new TestMessage("sensor", 2));

        // Published in order on one channel: once the second has arrived, the first would have too.
        var received = await _inbox.NextAsync();
        Assert.Equal("sensor", received.Message.Name);
        Assert.False(_inbox.TryTake(out _));
    }

    [Fact]
    public async Task Message_the_handler_rejects_goes_to_the_dead_letter_queue()
    {
        var subscription = NewSubscription("#");
        using var host = await StartAsync<FailingHandler>(subscription);

        await Publisher(host).PublishAsync(subscription.Exchange, "sensor.kitchen", new TestMessage("kitchen", 21));
        await _inbox.NextAsync();

        Assert.Equal(1u, await WaitForMessageCountAsync(Topology.DeadLetterQueue(subscription.Queue), expected: 1));
        Assert.Equal(0u, await WaitForMessageCountAsync(subscription.Queue, expected: 0));
    }

    [Fact]
    public async Task Trace_continues_from_publisher_to_handler()
    {
        using var source = new ActivitySource("RabbitMqAdapter.Tests");
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == source.Name || s.Name.StartsWith("RabbitMQ.Client", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);

        var subscription = NewSubscription("#");
        using var host = await StartAsync<RecordingHandler>(subscription);

        ActivityTraceId traceId;
        using (var activity = source.StartActivity("publish test"))
        {
            traceId = activity!.TraceId;
            await Publisher(host).PublishAsync(subscription.Exchange, "sensor.kitchen", new TestMessage("kitchen", 21));
        }

        var received = await _inbox.NextAsync();
        Assert.Equal(traceId, received.TraceId);
    }

    private static MessageSubscription NewSubscription(string routingKey)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        return new MessageSubscription($"test-{id}", $"test-{id}.queue", routingKey);
    }

    private static IMessagePublisher Publisher(IHost host) => host.Services.GetRequiredService<IMessagePublisher>();

    private async Task<IHost> StartAsync<THandler>(MessageSubscription subscription)
        where THandler : class, IMessageHandler<TestMessage>
    {
        var host = await broker.StartHostAsync(services => services
            .AddSingleton(_inbox)
            .AddRabbitMqConsumer<TestMessage, THandler>(subscription));

        // The consumer declares and binds its queue in the background. Until then the exchange routes
        // nowhere and a published message would be dropped.
        await WaitForConsumerAsync(subscription.Queue);
        return host;
    }

    private async Task WaitForConsumerAsync(string queue)
    {
        await using var connection = await broker.ConnectAsync();

        for (var attempt = 0; attempt < 100; attempt++)
        {
            // A passive declare of a missing queue closes the channel, so use a fresh one each time.
            await using var channel = await connection.CreateChannelAsync();
            try
            {
                if ((await channel.QueueDeclarePassiveAsync(queue)).ConsumerCount > 0)
                {
                    return;
                }
            }
            catch (OperationInterruptedException)
            {
                // Not declared yet.
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"No consumer on {queue} after 10 s.");
    }

    private async Task<uint> WaitForMessageCountAsync(string queue, uint expected)
    {
        await using var connection = await broker.ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();

        uint count = 0;
        for (var attempt = 0; attempt < 50; attempt++)
        {
            count = (await channel.QueueDeclarePassiveAsync(queue)).MessageCount;
            if (count == expected)
            {
                break;
            }

            await Task.Delay(100);
        }

        return count;
    }
}
