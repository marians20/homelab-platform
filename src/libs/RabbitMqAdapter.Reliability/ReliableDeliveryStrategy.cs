using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace RabbitMqAdapter.Reliability;

/// <summary>
/// Retries a failed message through the broker and pauses the consumer while its handler keeps failing.
/// </summary>
/// <remarks>
/// A failed message is republished to <c>{queue}.retry</c> with an expiration of
/// <see cref="ConsumerReliabilityOptions.RetryDelay"/>. When it expires, RabbitMQ moves it back to the consumer's
/// queue. After <see cref="ConsumerReliabilityOptions.MaxAttempts"/> it goes to the DLQ instead.
/// While the circuit is open the consumer holds the current message and takes no new ones: the rest wait in
/// RabbitMQ.
/// </remarks>
internal sealed class ReliableDeliveryStrategy(ConsumerReliabilityOptions options, TimeProvider time, ILogger<ReliableDeliveryStrategy> logger) : IDeliveryStrategy
{
    private readonly CircuitBreaker _breaker = new(options.BreakerFailureThreshold, options.BreakDuration, time);
    private IChannel? _channel;
    private string _queue = string.Empty;

    public static string RetryQueue(string queue) => $"{queue}.retry";

    public async Task InitializeAsync(IChannel channel, MessageSubscription subscription, CancellationToken cancellationToken)
    {
        _channel = channel;
        _queue = subscription.Queue;

        // Expired messages go back to the consumer's own queue, so only this consumer sees the retry.
        await channel.QueueDeclareAsync(
            RetryQueue(_queue),
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = string.Empty,
                ["x-dead-letter-routing-key"] = _queue,
            },
            cancellationToken: cancellationToken);
    }

    public async Task<DeliveryOutcome> HandleAsync(DeliveredMessage message, Func<CancellationToken, Task> handle, CancellationToken cancellationToken)
    {
        var context = message.Context;
        try
        {
            var pause = _breaker.RemainingBreak;
            if (pause > TimeSpan.Zero)
            {
                await Task.Delay(pause, time, cancellationToken);
            }

            await handle(cancellationToken);
            _breaker.RecordSuccess();
            return DeliveryOutcome.Ack;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return DeliveryOutcome.Requeue;
        }
        catch (Exception ex)
        {
            if (_breaker.RecordFailure())
            {
                logger.LogWarning("Circuit open for {Queue}: pausing for {Seconds} s.", _queue, options.BreakDuration.TotalSeconds);
            }

            if (context.Attempt >= options.MaxAttempts)
            {
                logger.LogError(ex, "Message {MessageId} ({RoutingKey}) failed on attempt {Attempt} of {MaxAttempts}; sending it to the DLQ.", context.MessageId, context.RoutingKey, context.Attempt, options.MaxAttempts);
                return DeliveryOutcome.DeadLetter;
            }

            return await RetryLaterAsync(message, ex, cancellationToken);
        }
    }

    private async Task<DeliveryOutcome> RetryLaterAsync(DeliveredMessage message, Exception failure, CancellationToken cancellationToken)
    {
        var context = message.Context;
        try
        {
            // Not the stopping token: once started, the copy must be confirmed before the original is acked.
            await _channel!.BasicPublishAsync(string.Empty, RetryQueue(_queue), mandatory: false, RetryProperties(message), message.Body, CancellationToken.None);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Message {MessageId} ({RoutingKey}) could not be scheduled for a retry; putting it back on the queue.", context.MessageId, context.RoutingKey);
            return DeliveryOutcome.Requeue;
        }

        logger.LogWarning(failure, "Message {MessageId} ({RoutingKey}) failed on attempt {Attempt} of {MaxAttempts}; retrying in {Seconds} s.", context.MessageId, context.RoutingKey, context.Attempt, options.MaxAttempts, options.RetryDelay.TotalSeconds);
        return DeliveryOutcome.Ack;
    }

    private BasicProperties RetryProperties(DeliveredMessage message)
    {
        var original = message.Properties;
        var headers = original.Headers is null ? new Dictionary<string, object?>() : new Dictionary<string, object?>(original.Headers);
        headers[MessageHeaders.Attempt] = message.Context.Attempt + 1;
        headers[MessageHeaders.OriginalRoutingKey] = Encoding.UTF8.GetBytes(message.Context.RoutingKey);

        return new BasicProperties
        {
            ContentType = original.ContentType,
            Type = original.Type,
            MessageId = original.MessageId,
            Timestamp = original.Timestamp,
            DeliveryMode = DeliveryModes.Persistent,
            Expiration = ((long)options.RetryDelay.TotalMilliseconds).ToString(CultureInfo.InvariantCulture),
            Headers = headers,
        };
    }
}
