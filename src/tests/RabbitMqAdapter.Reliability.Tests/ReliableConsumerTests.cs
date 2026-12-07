using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMqAdapter.Tests;

namespace RabbitMqAdapter.Reliability.Tests;

/// <summary>End to end against a real broker: needs Docker.</summary>
public sealed class ReliableConsumerTests(RabbitMqFixture broker) : IClassFixture<RabbitMqFixture>
{
    [Fact]
    public async Task Failed_message_is_retried_until_the_handler_succeeds()
    {
        var script = new Script(fail: context => context.Attempt < 3);
        var subscription = NewSubscription();
        using var host = await StartAsync(script, subscription, o =>
        {
            o.MaxAttempts = 5;
            o.RetryDelay = TimeSpan.FromMilliseconds(200);
            o.BreakerFailureThreshold = 0;
        });

        await Publisher(host).PublishAsync(subscription.Exchange, "sensor.kitchen", new Ping(1));

        var calls = new[] { await script.NextAsync(), await script.NextAsync(), await script.NextAsync() };
        Assert.Equal([1, 2, 3], calls.Select(c => c.Context.Attempt));
        Assert.All(calls, c => Assert.Equal("sensor.kitchen", c.Context.RoutingKey));
        Assert.Single(calls.Select(c => c.Context.MessageId).Distinct());
        Assert.True(calls[1].At - calls[0].At >= TimeSpan.FromMilliseconds(150), "The retry should wait for RetryDelay.");

        Assert.False(await script.AnyMoreWithinAsync(TimeSpan.FromMilliseconds(500)));
        Assert.Equal(0u, await broker.WaitForMessageCountAsync(Dlq(subscription.Queue), expected: 0));
    }

    [Fact]
    public async Task Message_goes_to_the_DLQ_after_the_last_attempt()
    {
        var script = new Script(fail: _ => true);
        var subscription = NewSubscription();
        using var host = await StartAsync(script, subscription, o =>
        {
            o.MaxAttempts = 3;
            o.RetryDelay = TimeSpan.FromMilliseconds(100);
            o.BreakerFailureThreshold = 0;
        });

        await Publisher(host).PublishAsync(subscription.Exchange, "sensor.kitchen", new Ping(1));

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            Assert.Equal(attempt, (await script.NextAsync()).Context.Attempt);
        }

        Assert.Equal(1u, await broker.WaitForMessageCountAsync(Dlq(subscription.Queue), expected: 1));
        Assert.Equal(0u, await broker.WaitForMessageCountAsync(ReliableDeliveryStrategy.RetryQueue(subscription.Queue), expected: 0));
        Assert.False(await script.AnyMoreWithinAsync(TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task Consumer_pauses_while_the_circuit_is_open()
    {
        var breakDuration = TimeSpan.FromSeconds(1);
        var script = new Script(fail: _ => true);
        var subscription = NewSubscription();
        using var host = await StartAsync(script, subscription, o =>
        {
            o.MaxAttempts = 1;
            o.BreakerFailureThreshold = 2;
            o.BreakDuration = breakDuration;
        });
        var publisher = Publisher(host);

        for (var id = 1; id <= 3; id++)
        {
            await publisher.PublishAsync(subscription.Exchange, "sensor.kitchen", new Ping(id));
        }

        var first = await script.NextAsync();
        var second = await script.NextAsync();
        var third = await script.NextAsync();

        Assert.True(second.At - first.At < TimeSpan.FromMilliseconds(500), "The circuit is still closed after one failure.");
        Assert.True(third.At - second.At >= breakDuration - TimeSpan.FromMilliseconds(100), "The third message should wait for the break.");
        Assert.Equal(3u, await broker.WaitForMessageCountAsync(Dlq(subscription.Queue), expected: 3));
    }

    private static MessageSubscription NewSubscription()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        return new MessageSubscription($"test-{id}", $"test-{id}.queue", "#");
    }

    // The DLQ name is part of the core adapter's wire format.
    private static string Dlq(string queue) => $"{queue}.dlq";

    private static IMessagePublisher Publisher(IHost host) => host.Services.GetRequiredService<IMessagePublisher>();

    private async Task<IHost> StartAsync(Script script, MessageSubscription subscription, Action<ConsumerReliabilityOptions> configure)
    {
        var host = await broker.StartHostAsync(services => services
            .AddSingleton(script)
            .AddReliableRabbitMqConsumer<Ping, ScriptedHandler>(subscription, configure));

        await broker.WaitForConsumerAsync(subscription.Queue);
        return host;
    }
}
