using System.Threading.Channels;

namespace RabbitMqAdapter.Reliability.Tests;

public sealed record Ping(int Id);

/// <summary>Decides when the handler fails, and records every call so a test can wait for it.</summary>
public sealed class Script(Func<MessageContext, bool> fail)
{
    private readonly Channel<Call> _calls = Channel.CreateUnbounded<Call>();

    public bool ShouldFail(MessageContext context) => fail(context);

    public void Record(Ping message, MessageContext context) => _calls.Writer.TryWrite(new Call(message, context, DateTimeOffset.UtcNow));

    public async Task<Call> NextAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        return await _calls.Reader.ReadAsync(cts.Token);
    }

    public async Task<bool> AnyMoreWithinAsync(TimeSpan wait)
    {
        await Task.Delay(wait);
        return _calls.Reader.TryRead(out _);
    }

    public sealed record Call(Ping Message, MessageContext Context, DateTimeOffset At);
}

public sealed class ScriptedHandler(Script script) : IMessageHandler<Ping>
{
    public Task HandleAsync(Ping message, MessageContext context, CancellationToken cancellationToken)
    {
        script.Record(message, context);
        return script.ShouldFail(context)
            ? Task.FromException(new InvalidOperationException("Failing on purpose."))
            : Task.CompletedTask;
    }
}
