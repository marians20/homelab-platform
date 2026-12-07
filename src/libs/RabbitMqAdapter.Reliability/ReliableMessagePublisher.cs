using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using RabbitMQ.Client.Exceptions;

namespace RabbitMqAdapter.Reliability;

/// <summary>
/// Wraps the plain publisher: retries a failed publish with exponential backoff, and fails at once while the
/// broker keeps failing (circuit open), throwing <see cref="BrokenCircuitException"/>.
/// </summary>
internal sealed class ReliableMessagePublisher(IMessagePublisher inner, ResiliencePipeline pipeline) : IMessagePublisher
{
    /// <summary>Retry outside, circuit breaker inside: an open circuit is not retried, it fails the call at once.</summary>
    public static ResiliencePipeline CreatePipeline(PublisherReliabilityOptions options, TimeProvider time, ILogger logger)
    {
        // Broker or connection trouble. Anything else (e.g. a message that cannot be serialized) fails for good.
        var transient = new PredicateBuilder()
            .Handle<RabbitMQClientException>()
            .Handle<IOException>()
            .Handle<TimeoutException>();

        var builder = new ResiliencePipelineBuilder { TimeProvider = time };

        if (options.MaxRetryAttempts > 0)
        {
            builder.AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = transient,
                MaxRetryAttempts = options.MaxRetryAttempts,
                Delay = options.RetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = args =>
                {
                    logger.LogWarning(args.Outcome.Exception, "Publish failed; retry {Attempt} in {Delay}.", args.AttemptNumber + 1, args.RetryDelay);
                    return ValueTask.CompletedTask;
                },
            });
        }

        return builder
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                ShouldHandle = transient,
                FailureRatio = options.BreakerFailureRatio,
                MinimumThroughput = options.BreakerMinimumThroughput,
                SamplingDuration = options.SamplingDuration,
                BreakDuration = options.BreakDuration,
                OnOpened = args =>
                {
                    logger.LogWarning(args.Outcome.Exception, "Publish circuit open: failing publishes for {Duration}.", args.BreakDuration);
                    return ValueTask.CompletedTask;
                },
            })
            .Build();
    }

    public Task PublishAsync<TMessage>(string exchange, string routingKey, TMessage message, CancellationToken cancellationToken = default) =>
        pipeline.ExecuteAsync(
            static (state, ct) => new ValueTask(state.inner.PublishAsync(state.exchange, state.routingKey, state.message, ct)),
            (inner, exchange, routingKey, message),
            cancellationToken).AsTask();
}
