namespace LoggingAndTelemetry;

/// <summary>
/// Where logs, metrics and traces go. Bound from the <c>Observability</c> configuration section.
/// Every destination is optional: one that is not configured is simply not used.
/// </summary>
public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>
    /// Gets or sets the name the service reports in logs, metrics and traces. Defaults to the application name.
    /// It is also the name of the service's own <see cref="System.Diagnostics.ActivitySource"/> and <c>Meter</c>.
    /// </summary>
    public string? ServiceName { get; set; }

    /// <summary>
    /// Gets or sets the Seq server, e.g. <c>http://localhost:5341</c>. Logs go straight to Seq only when it is set and
    /// <see cref="OtlpEndpoint"/> is not; otherwise the collector forwards them.
    /// </summary>
    public Uri? SeqUrl { get; set; }

    /// <summary>Gets or sets the Seq API key, if the server requires one.</summary>
    public string? SeqApiKey { get; set; }

    /// <summary>
    /// Gets or sets the OTLP collector, e.g. <c>http://localhost:4317</c> (gRPC).
    /// Logs, metrics and traces are exported over OTLP only when set.
    /// </summary>
    public Uri? OtlpEndpoint { get; set; }

    /// <summary>Gets or sets the port of the Prometheus scrape endpoint (<c>/metrics</c>). 0 turns it off.</summary>
    public int PrometheusPort { get; set; }
}
