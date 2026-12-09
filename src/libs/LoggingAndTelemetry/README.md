# LoggingAndTelemetry

Logging (Serilog: console, plus OTLP or Seq), metrics (Prometheus + OTLP) and tracing (OTLP) for any host.

```csharp
using LoggingAndTelemetry;

var builder = WebApplication.CreateBuilder(args);   // or Host.CreateApplicationBuilder(args)

builder.AddSerilogLogging();
builder.AddMetrics();
builder.AddTracing();
```

Each call is independent: use only the ones you need.

## Configuration

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": { "Microsoft.AspNetCore": "Warning" }
    }
  },
  "Observability": {
    "ServiceName": "api",
    "SeqUrl": "http://localhost:5341",
    "SeqApiKey": null,
    "OtlpEndpoint": "http://localhost:4317",
    "PrometheusPort": 9464
  }
}
```

| Setting          | Default          | Effect                                                              |
|------------------|------------------|---------------------------------------------------------------------|
| `ServiceName`    | application name | Name in logs, metrics and traces; also your own `ActivitySource`/`Meter` name |
| `SeqUrl`         | not set          | Logs go straight to Seq when set and `OtlpEndpoint` is not          |
| `OtlpEndpoint`   | not set          | Logs, metrics and traces are exported over OTLP (gRPC) only when set. Logs then go only there, never to Seq as well |
| `PrometheusPort` | `0` (off)        | Serves `http://*:{port}/metrics` on its own port                     |

Log levels come from the standard `Serilog` section. The sinks are added in code, so don't also list them under
`Serilog:WriteTo`.

To override anything from Program.cs, pass a callback. It runs after the configuration is read:

```csharp
builder.AddTracing(o => o.OtlpEndpoint = new Uri("http://otel-collector:4317"));
```

## What is collected

- **Metrics**: ASP.NET Core and Kestrel, `HttpClient`, the .NET runtime, and a `Meter` named after the service.
- **Traces**: incoming requests, outgoing `HttpClient` calls, and an `ActivitySource` named after the service.
  Traces are recorded even with no exporter, so every log event carries `TraceId` and `SpanId`.

Both use the instrumentation built into .NET, so no ASP.NET Core dependency: the same code serves the Api and the
Worker. To trace or measure another source:

```csharp
builder.Services.ConfigureOpenTelemetryTracerProvider(t => t.AddSource("MyLibrary"));
builder.Services.ConfigureOpenTelemetryMeterProvider(m => m.AddMeter("MyLibrary"));
```
