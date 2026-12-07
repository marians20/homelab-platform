using ConfigurationPlaceholders;
using HomeAssistantBridge;
using LoggingAndTelemetry;
using OpenTelemetry.Trace;
using RabbitMqAdapter;
using RabbitMqAdapter.Reliability;
using Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddEnvironmentPlaceholders();

builder.AddSerilogLogging();
builder.AddMetrics();
builder.AddTracing();

builder.Services.AddHomeAssistantBridge();
builder.Services.AddRabbitMq();
builder.Services.AddRabbitMqPublisherReliability();

// RabbitMQ.Client traces publishing itself; the trace continues in whoever consumes the message.
builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource("RabbitMQ.Client.*"));

builder.Services.AddHealthChecks().AddHomeAssistant(timeout: TimeSpan.FromSeconds(30));

builder.Services.AddOptions<SensorPollingOptions>()
    .BindConfiguration(SensorPollingOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHostedService<BackgroundWorker>();

var host = builder.Build();
host.Run();
