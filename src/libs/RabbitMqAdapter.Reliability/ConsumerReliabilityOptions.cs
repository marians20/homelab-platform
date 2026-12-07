using System.ComponentModel.DataAnnotations;

namespace RabbitMqAdapter.Reliability;

/// <summary>Retries and circuit breaker of one consumer. Set in code when the consumer is registered.</summary>
public sealed class ConsumerReliabilityOptions
{
    /// <summary>
    /// Gets or sets how many times a message is handed to the handler, the first time included. After the last
    /// failed attempt it goes to the DLQ. 1 means no retries.
    /// </summary>
    [Range(1, 100)]
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Gets or sets how long a failed message waits in the retry queue before it is delivered again.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "1.00:00:00")]
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets how many handler failures in a row open the circuit and pause the consumer. 0 turns the
    /// circuit breaker off.
    /// </summary>
    [Range(0, 1000)]
    public int BreakerFailureThreshold { get; set; } = 5;

    /// <summary>Gets or sets how long the consumer pauses once the circuit opens, before it tries one message again.</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "1.00:00:00")]
    public TimeSpan BreakDuration { get; set; } = TimeSpan.FromSeconds(30);
}
