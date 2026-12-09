using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Sinks.OpenTelemetry;

namespace LoggingAndTelemetry;

/// <summary>
/// Logging, metrics and tracing for any host: <c>WebApplication.CreateBuilder</c> or <c>Host.CreateApplicationBuilder</c>.
/// Each method reads <see cref="ObservabilityOptions"/> from the <c>Observability</c> section; the optional
/// callback runs after that, so Program.cs has the last word.
/// </summary>
public static class HostApplicationBuilderExtensions
{
    /// <summary>
    /// Replaces the default logging with Serilog, writing to the console and to one more place: the OTLP collector
    /// when <see cref="ObservabilityOptions.OtlpEndpoint"/> is set (it forwards them to Seq and Loki), otherwise Seq
    /// when <see cref="ObservabilityOptions.SeqUrl"/> is set.
    /// </summary>
    /// <remarks>
    /// Never both, so Seq does not get each event twice. Log levels come from the standard <c>Serilog</c> section
    /// (<c>MinimumLevel</c>, <c>Override</c>). The sinks are added here, so do not list them under
    /// <c>Serilog:WriteTo</c> as well.
    /// </remarks>
    /// <typeparam name="TBuilder">The host builder type, returned for chaining.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Optional changes to the options read from configuration.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder AddSerilogLogging<TBuilder>(this TBuilder builder, Action<ObservabilityOptions>? configure = null)
        where TBuilder : IHostApplicationBuilder
    {
        var options = ReadOptions(builder, configure);

        builder.Services.AddSerilog((services, logger) =>
        {
            logger.ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", options.ServiceName)
                .WriteTo.Console();

            if (options.OtlpEndpoint is not null)
            {
                logger.WriteTo.OpenTelemetry(otlp =>
                {
                    otlp.Endpoint = options.OtlpEndpoint.AbsoluteUri;
                    otlp.Protocol = OtlpProtocol.Grpc;
                    otlp.ResourceAttributes = new Dictionary<string, object> { ["service.name"] = options.ServiceName! };
                });
            }
            else if (options.SeqUrl is not null)
            {
                logger.WriteTo.Seq(options.SeqUrl.AbsoluteUri, apiKey: options.SeqApiKey);
            }
        });

        return builder;
    }

    /// <summary>
    /// Collects metrics from ASP.NET Core, Kestrel, <see cref="HttpClient"/>, the .NET runtime and the service's own
    /// <c>Meter</c>, and exposes them to Prometheus and/or OTLP.
    /// </summary>
    /// <typeparam name="TBuilder">The host builder type, returned for chaining.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Optional changes to the options read from configuration.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder AddMetrics<TBuilder>(this TBuilder builder, Action<ObservabilityOptions>? configure = null)
        where TBuilder : IHostApplicationBuilder
    {
        var options = ReadOptions(builder, configure);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(options.ServiceName!))
            .WithMetrics(metrics =>
            {
                metrics.AddMeter(
                    options.ServiceName!,
                    "Microsoft.AspNetCore.Hosting",
                    "Microsoft.AspNetCore.Server.Kestrel",
                    "System.Net.Http",
                    "System.Runtime");

                if (options.OtlpEndpoint is not null)
                {
                    metrics.AddOtlpExporter(otlp => otlp.Endpoint = options.OtlpEndpoint);
                }

                if (options.PrometheusPort > 0)
                {
                    metrics.AddPrometheusHttpListener(prometheus =>
                    {
                        prometheus.Port = options.PrometheusPort;

                        // Every interface, so Prometheus can scrape a container from outside.
                        // Host only takes a parseable host name, so the wildcard goes on the listener itself.
                        prometheus.ConfigureHttpListener = (_, listener) =>
                        {
                            listener.Prefixes.Clear();
                            listener.Prefixes.Add($"http://*:{options.PrometheusPort}/");
                        };
                    });
                }
            });

        return builder;
    }

    /// <summary>
    /// Traces incoming ASP.NET Core requests, outgoing <see cref="HttpClient"/> calls and the service's own
    /// <see cref="System.Diagnostics.ActivitySource"/>, and exports them over OTLP when <see cref="ObservabilityOptions.OtlpEndpoint"/>
    /// is set.
    /// </summary>
    /// <remarks>
    /// Traces are recorded even without an exporter, so logs still carry a <c>TraceId</c> and <c>SpanId</c>.
    /// To trace another source, call <c>builder.Services.ConfigureOpenTelemetryTracerProvider(t => t.AddSource("Name"))</c>.
    /// </remarks>
    /// <typeparam name="TBuilder">The host builder type, returned for chaining.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Optional changes to the options read from configuration.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder AddTracing<TBuilder>(this TBuilder builder, Action<ObservabilityOptions>? configure = null)
        where TBuilder : IHostApplicationBuilder
    {
        var options = ReadOptions(builder, configure);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(options.ServiceName!))
            .WithTracing(tracing =>
            {
                tracing.AddSource(options.ServiceName!, "Microsoft.AspNetCore", "System.Net.Http");

                if (options.OtlpEndpoint is not null)
                {
                    tracing.AddOtlpExporter(otlp => otlp.Endpoint = options.OtlpEndpoint);
                }
            });

        return builder;
    }

    private static ObservabilityOptions ReadOptions(IHostApplicationBuilder builder, Action<ObservabilityOptions>? configure)
    {
        var options = builder.Configuration.GetSection(ObservabilityOptions.SectionName).Get<ObservabilityOptions>()
            ?? new ObservabilityOptions();
        configure?.Invoke(options);

        if (string.IsNullOrWhiteSpace(options.ServiceName))
        {
            options.ServiceName = builder.Environment.ApplicationName;
        }

        return options;
    }
}
