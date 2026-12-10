using Actuators;
using ConfigurationPlaceholders;
using Heating;
using HomeAssistantBridge;
using LoggingAndTelemetry;
using OpenTelemetry.Trace;
using Persistence;
using RabbitMqAdapter;
using RabbitMqAdapter.Reliability;
using SensorCatalog;
using Worker;
using Worker.Sensors;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddEnvironmentPlaceholders();

builder.AddSerilogLogging();
builder.AddMetrics();
builder.AddTracing();

builder.Services.AddHomeAssistantBridge();
builder.Services.AddPolledSensorReadings();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddSensorDiscovery();
builder.Services.AddActuatorDiscovery();
builder.Services.AddHeatingController();
builder.Services.AddRabbitMq();
builder.Services.AddRabbitMqPublisherReliability();

// RabbitMQ.Client traces publishing itself; the trace continues in whoever consumes the message.
builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource("RabbitMQ.Client.*"));

builder.Services.AddHealthChecks().AddHomeAssistant(timeout: TimeSpan.FromSeconds(30));

builder.Services.AddOptions<SensorPollingOptions>()
    .BindConfiguration(SensorPollingOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<SensorReadingPublisher>();
builder.Services.AddHostedService<BackgroundWorker>();
builder.Services.AddHostedService<SensorWatcher>();

var host = builder.Build();
host.Run();
