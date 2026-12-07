using System.Diagnostics;
using System.Threading.Channels;

namespace RabbitMqAdapter.Tests;

public sealed record TestMessage(string Name, int Value);

/// <summary>What a handler saw, including the trace it ran under.</summary>
public sealed record Received(TestMessage Message, MessageContext Context, ActivityTraceId? TraceId);

/// <summary>Collects what handlers receive, so a test can wait for it.</summary>
public sealed class Inbox
{
    private readonly Channel<Received> _items = Channel.CreateUnbounded<Received>();

    public void Add(Received item) => _items.Writer.TryWrite(item);

    public async Task<Received> NextAsync(TimeSpan? timeout = null)
    {
        using var cts = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(10));
        return await _items.Reader.ReadAsync(cts.Token);
    }

    public bool TryTake(out Received? item) => _items.Reader.TryRead(out item);
}

public sealed class RecordingHandler(Inbox inbox) : IMessageHandler<TestMessage>
{
    public Task HandleAsync(TestMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        inbox.Add(new Received(message, context, Activity.Current?.TraceId));
        return Task.CompletedTask;
    }
}

public sealed class FailingHandler(Inbox inbox) : IMessageHandler<TestMessage>
{
    public Task HandleAsync(TestMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        inbox.Add(new Received(message, context, Activity.Current?.TraceId));
        throw new InvalidOperationException("Handler failed on purpose.");
    }
}

public sealed class CancelledHandler : IMessageHandler<TestMessage>
{
    public Task HandleAsync(TestMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
