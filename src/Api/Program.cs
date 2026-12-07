using Api.ErrorHandling;
using Api.Messaging;
using ConfigurationPlaceholders;
using HomeAssistantBridge;
using LoggingAndTelemetry;
using Messaging.Sensors;
using OpenTelemetry.Trace;
using Persistence;
using RabbitMqAdapter;
using RabbitMqAdapter.Reliability;
using SensorCatalog;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentPlaceholders();

builder.AddSerilogLogging();
builder.AddMetrics();
builder.AddTracing();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<SensorReadExceptionHandler>();
builder.Services.AddHomeAssistantBridge();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddSensorCatalog();

builder.Services.AddRabbitMq();
builder.Services.AddReliableRabbitMqConsumer<SensorReadingMessage, SensorReadingLogger>(SensorTopics.Readings("api.sensor-readings"));
builder.Services.AddReliableRabbitMqConsumer<SensorStatusChangedMessage, SensorStatusChangedLogger>(SensorTopics.StatusChanges("api.sensor-status"));

// RabbitMQ.Client traces consuming itself, continuing the trace the publisher started.
builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource("RabbitMQ.Client.*"));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();

// Enabled in every environment: the API only runs on the home network.
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Homelab Platform API v1"));

app.MapControllers();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast(
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.Run();

internal record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
