using System.ComponentModel.DataAnnotations;

namespace RabbitMqAdapter.Reliability;

/// <summary>Retries and circuit breaker of <see cref="IMessagePublisher"/>.</summary>
public sealed class PublisherReliabilityOptions
{
    /// <summary>Gets or sets how many times a failed publish is retried. 0 means no retries.</summary>
    [Range(0, 10)]
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>Gets or sets the delay before the first retry. It doubles for each further retry, with jitter.</summary>
    [Range(typeof(TimeSpan), "00:00:00", "00:01:00")]
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets or sets the share of failed publishes, within <see cref="SamplingDuration"/>, that opens the circuit.
    /// </summary>
    [Range(0.01, 1.0)]
    public double BreakerFailureRatio { get; set; } = 0.5;

    /// <summary>Gets or sets how many publishes <see cref="SamplingDuration"/> must hold before the circuit can open.</summary>
    [Range(2, 1000)]
    public int BreakerMinimumThroughput { get; set; } = 5;

    /// <summary>Gets or sets the window over which failures are counted.</summary>
    [Range(typeof(TimeSpan), "00:00:00.5", "01:00:00")]
    public TimeSpan SamplingDuration { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets how long publishes fail at once, without reaching the broker, after the circuit opens.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.5", "01:00:00")]
    public TimeSpan BreakDuration { get; set; } = TimeSpan.FromSeconds(30);
}
