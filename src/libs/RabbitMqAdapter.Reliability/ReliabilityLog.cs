using Microsoft.Extensions.Logging;

namespace RabbitMqAdapter.Reliability;

/// <summary>The log messages of the RabbitMqAdapter.Reliability project, generated at compile time.</summary>
internal static partial class ReliabilityLog
{
    [LoggerMessage(LogLevel.Warning, "Publish failed; retry {Attempt} in {Delay}.")]
    public static partial void PublishRetrying(this ILogger logger, Exception? exception, int attempt, TimeSpan delay);

    [LoggerMessage(LogLevel.Warning, "Publish circuit open: failing publishes for {Duration}.")]
    public static partial void PublishCircuitOpen(this ILogger logger, Exception? exception, TimeSpan duration);

    [LoggerMessage(LogLevel.Warning, "Circuit open for {Queue}: pausing for {Seconds} s.")]
    public static partial void ConsumerCircuitOpen(this ILogger logger, string queue, double seconds);

    [LoggerMessage(LogLevel.Error, "Message {MessageId} ({RoutingKey}) failed on attempt {Attempt} of {MaxAttempts}; sending it to the DLQ.")]
    public static partial void MessageGivenUp(this ILogger logger, Exception exception, string? messageId, string routingKey, int attempt, int maxAttempts);

    [LoggerMessage(LogLevel.Error, "Message {MessageId} ({RoutingKey}) could not be scheduled for a retry; putting it back on the queue.")]
    public static partial void RetrySchedulingFailed(this ILogger logger, Exception exception, string? messageId, string routingKey);

    [LoggerMessage(LogLevel.Warning, "Message {MessageId} ({RoutingKey}) failed on attempt {Attempt} of {MaxAttempts}; retrying in {Seconds} s.")]
    public static partial void MessageRetrying(this ILogger logger, Exception exception, string? messageId, string routingKey, int attempt, int maxAttempts, double seconds);
}
