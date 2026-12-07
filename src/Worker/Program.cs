using ConfigurationPlaceholders;
using HomeAssistantBridge;
using LoggingAndTelemetry;
using Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.AddEnvironmentPlaceholders();

builder.AddSerilogLogging();
builder.AddMetrics();
builder.AddTracing();

builder.Services.AddHomeAssistantBridge();
builder.Services.AddHealthChecks().AddHomeAssistant(timeout: TimeSpan.FromSeconds(30));

builder.Services.AddOptions<SensorPollingOptions>()
    .BindConfiguration(SensorPollingOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHostedService<BackgroundWorker>();

var host = builder.Build();
host.Run();
