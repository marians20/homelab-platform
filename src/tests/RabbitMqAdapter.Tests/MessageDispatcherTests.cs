using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;

namespace RabbitMqAdapter.Tests;

public sealed class MessageDispatcherTests
{
    private static readonly MessageContext Context = new("id-1", "sensor.kitchen", Redelivered: false);
    private static readonly IDeliveryStrategy Strategy = new DefaultDeliveryStrategy(NullLogger<DefaultDeliveryStrategy>.Instance);

    [Fact]
    public async Task Valid_message_is_handled_and_acknowledged()
    {
        var (dispatcher, inbox) = Create<RecordingHandler>();

        var outcome = await dispatcher.DispatchAsync(Deliver("""{"name":"kitchen","value":21}"""), Strategy, CancellationToken.None);

        Assert.Equal(DeliveryOutcome.Ack, outcome);
        Assert.True(inbox.TryTake(out var received));
        Assert.Equal(new TestMessage("kitchen", 21), received!.Message);
        Assert.Equal(Context, received.Context);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task Unreadable_message_is_dead_lettered_without_calling_the_handler(string body)
    {
        var (dispatcher, inbox) = Create<RecordingHandler>();

        var outcome = await dispatcher.DispatchAsync(Deliver(body), Strategy, CancellationToken.None);

        Assert.Equal(DeliveryOutcome.DeadLetter, outcome);
        Assert.False(inbox.TryTake(out _));
    }

    [Fact]
    public async Task Failing_handler_dead_letters_the_message()
    {
        var (dispatcher, _) = Create<FailingHandler>();

        var outcome = await dispatcher.DispatchAsync(Deliver("""{"name":"kitchen","value":21}"""), Strategy, CancellationToken.None);

        Assert.Equal(DeliveryOutcome.DeadLetter, outcome);
    }

    [Fact]
    public async Task Shutdown_during_handling_requeues_the_message()
    {
        var (dispatcher, _) = Create<CancelledHandler>();

        var outcome = await dispatcher.DispatchAsync(Deliver("""{"name":"kitchen","value":21}"""), Strategy, new CancellationToken(canceled: true));

        Assert.Equal(DeliveryOutcome.Requeue, outcome);
    }

    private static DeliveredMessage Deliver(string json) => new(Encoding.UTF8.GetBytes(json), new BasicProperties(), Context);

    private static (MessageDispatcher<TestMessage, THandler> Dispatcher, Inbox Inbox) Create<THandler>()
        where THandler : class, IMessageHandler<TestMessage>
    {
        var inbox = new Inbox();
        var services = new ServiceCollection()
            .AddSingleton(inbox)
            .AddScoped<THandler>()
            .BuildServiceProvider();

        var dispatcher = new MessageDispatcher<TestMessage, THandler>(
            services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<MessageDispatcher<TestMessage, THandler>>.Instance);

        return (dispatcher, inbox);
    }
}
