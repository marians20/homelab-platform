using Microsoft.Extensions.Logging.Abstractions;
using Polly.CircuitBreaker;
using RabbitMQ.Client.Exceptions;

namespace RabbitMqAdapter.Reliability.Tests;

public sealed class ReliableMessagePublisherTests
{
    [Fact]
    public async Task Transient_failures_are_retried_until_the_publish_succeeds()
    {
        var inner = new FakePublisher(call => call <= 2 ? BrokerDown() : null);

        await Create(inner, o => o.MaxRetryAttempts = 3).PublishAsync("sensors", "sensor.kitchen", 21);

        Assert.Equal(3, inner.Calls);
    }

    [Fact]
    public async Task Gives_up_after_the_last_retry()
    {
        var inner = new FakePublisher(_ => BrokerDown());

        await Assert.ThrowsAsync<BrokerUnreachableException>(() => Create(inner, o => o.MaxRetryAttempts = 2).PublishAsync("sensors", "sensor.kitchen", 21));

        Assert.Equal(3, inner.Calls);
    }

    [Fact]
    public async Task Other_failures_are_not_retried()
    {
        var inner = new FakePublisher(_ => new InvalidOperationException("Not a broker problem."));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Create(inner).PublishAsync("sensors", "sensor.kitchen", 21));

        Assert.Equal(1, inner.Calls);
    }

    [Fact]
    public async Task Open_circuit_fails_at_once_without_reaching_the_broker()
    {
        var inner = new FakePublisher(_ => BrokerDown());
        var publisher = Create(inner, o =>
        {
            o.MaxRetryAttempts = 0;
            o.BreakerMinimumThroughput = 2;
        });

        await Assert.ThrowsAsync<BrokerUnreachableException>(() => publisher.PublishAsync("sensors", "a", 1));
        await Assert.ThrowsAsync<BrokerUnreachableException>(() => publisher.PublishAsync("sensors", "b", 2));
        await Assert.ThrowsAsync<BrokenCircuitException>(() => publisher.PublishAsync("sensors", "c", 3));

        Assert.Equal(2, inner.Calls);
    }

    private static Exception BrokerDown() => new BrokerUnreachableException(new IOException("Connection refused"));

    private static ReliableMessagePublisher Create(FakePublisher inner, Action<PublisherReliabilityOptions>? configure = null)
    {
        var options = new PublisherReliabilityOptions { RetryDelay = TimeSpan.Zero };
        configure?.Invoke(options);

        return new ReliableMessagePublisher(inner, ReliableMessagePublisher.CreatePipeline(options, TimeProvider.System, NullLogger.Instance));
    }

    /// <summary>Fails the calls <c>failOnCall</c> returns an exception for (calls are numbered from 1).</summary>
    private sealed class FakePublisher(Func<int, Exception?> failOnCall) : IMessagePublisher
    {
        public int Calls { get; private set; }

        public Task PublishAsync<TMessage>(string exchange, string routingKey, TMessage message, CancellationToken cancellationToken = default)
        {
            var failure = failOnCall(++Calls);
            return failure is null ? Task.CompletedTask : Task.FromException(failure);
        }
    }
}
