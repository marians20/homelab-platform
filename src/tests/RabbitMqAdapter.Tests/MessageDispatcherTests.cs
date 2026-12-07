using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace RabbitMqAdapter.Tests;

public sealed class MessageDispatcherTests
{
    private static readonly MessageContext Context = new("id-1", "sensor.kitchen", Redelivered: false);

    [Fact]
    public async Task Valid_message_is_handled_and_acknowledged()
    {
        var (dispatcher, inbox) = Create<RecordingHandler>();

        var outcome = await dispatcher.DispatchAsync(Json("""{"name":"kitchen","value":21}"""), Context, CancellationToken.None);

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

        var outcome = await dispatcher.DispatchAsync(Json(body), Context, CancellationToken.None);

        Assert.Equal(DeliveryOutcome.DeadLetter, outcome);
        Assert.False(inbox.TryTake(out _));
    }

    [Fact]
    public async Task Failing_handler_dead_letters_the_message()
    {
        var (dispatcher, _) = Create<FailingHandler>();

        var outcome = await dispatcher.DispatchAsync(Json("""{"name":"kitchen","value":21}"""), Context, CancellationToken.None);

        Assert.Equal(DeliveryOutcome.DeadLetter, outcome);
    }

    [Fact]
    public async Task Shutdown_during_handling_requeues_the_message()
    {
        var (dispatcher, _) = Create<CancelledHandler>();

        var outcome = await dispatcher.DispatchAsync(Json("""{"name":"kitchen","value":21}"""), Context, new CancellationToken(canceled: true));

        Assert.Equal(DeliveryOutcome.Requeue, outcome);
    }

    private static ReadOnlyMemory<byte> Json(string json) => Encoding.UTF8.GetBytes(json);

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
