using System.Text.Json.Serialization;
using Accounts;
using Actuators;
using Api.Caching;
using Api.ErrorHandling;
using Api.Hubs;
using Api.Messaging;
using ConfigurationPlaceholders;
using Heating;
using HomeAssistantBridge;
using LoggingAndTelemetry;
using Messaging.Sensors;
using Microsoft.AspNetCore.HttpOverrides;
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
builder.Services.AddControllers()
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddSignalR();

// The frontend is served from its own origin. SignalR sends credentials, so origins are listed, never "*".
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));
builder.Services.AddExceptionHandler<CodedExceptionHandler>();
builder.Services.AddHomeAssistantBridge();
builder.Services.AddSensorReadingCache(builder.Configuration);
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddAccounts(builder.Configuration);

// A provider sign-in may send the browser back to the frontend's dev server too.
builder.Services.Configure<AccountsOptions>(accounts => accounts.ReturnOrigins = [.. accounts.ReturnOrigins, .. allowedOrigins]);

// Behind the frontend's nginx (and maybe a TLS proxy before it): use the browser's scheme and host, so the
// addresses given to Google, GitHub and Facebook are the ones the browser sees. The proxies are on the Docker network.
builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
});
builder.Services.AddSensorCatalog();
builder.Services.AddActuators();
builder.Services.AddHeating();

builder.Services.AddRabbitMq();
builder.Services.AddReliableRabbitMqConsumer<SensorReadingMessage, SensorReadingBroadcaster>(SensorTopics.Readings("api.sensor-readings"));
builder.Services.AddReliableRabbitMqConsumer<SensorStatusChangedMessage, SensorStatusChangedLogger>(SensorTopics.StatusChanges("api.sensor-status"));

// RabbitMQ.Client traces consuming itself, continuing the trace the publisher started.
builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource("RabbitMQ.Client.*"));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Every endpoint needs an approved account unless it says otherwise (Policies.Viewer is the fallback). The OpenAPI
// document is for admins; Swagger UI itself is static and shows it to whoever is signed in as one.
app.MapOpenApi().RequireAuthorization(Policies.Administrator);
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Homelab Platform API v1"));

app.MapControllers();
app.MapHub<SensorsHub>(SensorsHub.Path);

app.Run();
