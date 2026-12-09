using Microsoft.Extensions.Logging;

namespace RabbitMqAdapter;

/// <summary>The log messages of the RabbitMqAdapter project, generated at compile time.</summary>
internal static partial class RabbitMqAdapterLog
{
    [LoggerMessage(LogLevel.Error, "Handling message {MessageId} ({RoutingKey}) failed; sending it to the DLQ.")]
    public static partial void HandlingFailed(this ILogger logger, Exception exception, string? messageId, string routingKey);

    [LoggerMessage(LogLevel.Information, "Consuming {Queue} ({Exchange} {RoutingKey}).")]
    public static partial void Consuming(this ILogger logger, string queue, string exchange, string routingKey);

    [LoggerMessage(LogLevel.Warning, "Cannot start consuming {Queue}; retrying in {Seconds} s.")]
    public static partial void CannotStartConsuming(this ILogger logger, Exception exception, string queue, int seconds);

    [LoggerMessage(LogLevel.Error, "Message {MessageId} ({RoutingKey}) is not a valid {MessageType}; sending it to the DLQ.")]
    public static partial void InvalidMessage(this ILogger logger, Exception exception, string? messageId, string routingKey, string messageType);

    [LoggerMessage(LogLevel.Error, "Message {MessageId} ({RoutingKey}) is empty; sending it to the DLQ.")]
    public static partial void EmptyMessage(this ILogger logger, string? messageId, string routingKey);
}
