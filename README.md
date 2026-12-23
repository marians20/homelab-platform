# Homelab Platform

A .NET platform for the home network. It reads sensors and devices from Home Assistant and exposes them through
an HTTP API, with a background worker that polls them. Logs, metrics and traces go to a local observability stack.

## What's inside

| Part | Path | What it does |
|---|---|---|
| **Frontend** | `frontend` | React + Material UI dashboard of the sensors, updated live over SignalR. See its [README](frontend/README.md) |
| **Api** | `src/Api` | REST API, behind sign-in (`/api/v1/auth/…`, `/api/v1/users…`, `GET /api/v1/devices`, `GET /api/v1/sensors`, `GET /api/v1/sensors/{id}/history`, `POST /api/v1/sensors/discover`, `GET`/`PUT /api/v1/actuators…`, `/api/v1/heating/…`, `/api/v1/settings/export`/`import`, …) with Swagger UI |
| **Worker** | `src/Worker` | Background service: checks Home Assistant health, discovers temperature sensors, polls the enabled ones and publishes their readings to RabbitMQ |
| **Persistence** | `src/Persistence` | EF Core on PostgreSQL: the `DbContext`, entity configurations and migrations, applied at startup |
| **HomeAssistantBridge** | `src/modules/HomeAssistantBridge` | Home Assistant adapter (REST + WebSocket). See its [README](src/modules/HomeAssistantBridge/README.md) |
| **Accounts** | `src/modules/Accounts` | Sign-in with a password, Google, GitHub or Facebook; the roles Admin, User and Guest; the rules that say who may call what. See its [README](src/modules/Accounts/README.md) |
| **Actuators** | `src/modules/Actuators` | Execution elements: Home Assistant switches in the database, which the platform turns on and off; the boiler relay is kind `Boiler`. See its [README](src/modules/Actuators/README.md) |
| **Heating** | `src/modules/Heating` | The heating: zones, named levels, weekly programs, holidays, holds and boosts, all stored in the database, and the controller that switches the boiler from them every minute. See its [README](src/modules/Heating/README.md) |
| **SensorCatalog** | `src/modules/SensorCatalog` | Temperature sensors discovered in Home Assistant, kept in the database. See its [README](src/modules/SensorCatalog/README.md) |
| **ErrorReporting** | `src/libs/ErrorReporting` | Error codes and description patterns, and the exceptions that carry them. See its [README](src/libs/ErrorReporting/README.md) |
| **ConfigurationPlaceholders** | `src/libs/ConfigurationPlaceholders` | `${ENV_VAR}` placeholders in appsettings. See its [README](src/libs/ConfigurationPlaceholders/README.md) |
| **LoggingAndTelemetry** | `src/libs/LoggingAndTelemetry` | Serilog (console, plus OTLP or Seq), metrics and tracing (OTLP, Prometheus). See its [README](src/libs/LoggingAndTelemetry/README.md) |
| **Messaging.Sensors** | `src/libs/Messaging.Sensors` | Sensor messages (readings, status changes) the Worker publishes and the Api consumes. See its [README](src/libs/Messaging.Sensors/README.md) |
| **RabbitMqAdapter** | `src/libs/RabbitMqAdapter` | Publish and consume JSON messages through RabbitMQ. See its [README](src/libs/RabbitMqAdapter/README.md) |
| **RabbitMqAdapter.Reliability** | `src/libs/RabbitMqAdapter.Reliability` | Retries and circuit breakers for RabbitMqAdapter consumers and the publisher. See its [README](src/libs/RabbitMqAdapter.Reliability/README.md) |
| **Tests** | `src/tests` | xUnit tests. The `RabbitMqAdapter*.Tests`, `SensorCatalog.Tests`, `Actuators.Tests`, `Accounts.Tests` and `Heating.Tests` projects start containers, so they need Docker |
| **Infrastructure** | `docker-compose.yml`, `docker/` | Postgres, RabbitMQ, Redis, OpenTelemetry Collector, Seq, Loki, Prometheus, Tempo, Grafana |

```
                                 ┌─► Tempo (traces) ─────┐
  Api ─┐                         ├─► Prometheus (metrics)├─► Grafana
       ├─ OTLP ─► OTel Collector ┼─► Loki (logs) ────────┘
Worker ┘                         └─► Seq (logs)
```

## Prerequisites

- [.NET SDK 11](https://dotnet.microsoft.com/download) (the projects target `net11.0`)
- [Docker](https://www.docker.com/) with Docker Compose
- [Node.js 22+](https://nodejs.org/), only to work on the frontend outside Docker
- A Home Assistant instance and a **long-lived access token** (Home Assistant → Profile → Security)

Check the SDK with `dotnet --list-sdks`. If several are installed, make sure the `dotnet` you run sees 11.0.

## Onboarding

### 1. Clone and configure

```shell
git clone https://github.com/marians20/homelab-platform.git
cd homelab-platform
cp .env.example .env      # then fill in the passwords, HOME_ASSISTANT_API_KEY, ADMIN_EMAIL and ADMIN_PASSWORD
```

`.env` is read by Docker Compose and is ignored by git. The Home Assistant URL and the sensor mappings are in
`src/Api/appsettings.json` and `src/Worker/appsettings.json` (section `HomeAssistant`).

### 2. Run everything in Docker

```shell
docker compose up -d --build
```

Keep `--build` after pulling or changing code: without it, Docker Compose restarts the Api and Worker from their old
images.

Open the dashboard at http://localhost:8080, Swagger at http://localhost:5080/swagger and Grafana at
http://localhost:3000. All URLs are in the
[table below](#urls).

### First run: sign in

The platform asks everyone to sign in. A new system has no accounts, so:

1. Set `ADMIN_EMAIL` and `ADMIN_PASSWORD` (10 characters or more) in `.env` before the first start. At startup, while
   nobody is an admin, the Api creates that account and makes it Admin. It never changes the password of an account
   that exists.
2. Open http://localhost:8080 and sign in with them.
3. Other people create an account on the same screen, or continue with Google, GitHub or Facebook if you set those up.
   Their account **sees nothing** until you open **Users** and give it a role: Admin, User or Guest.

| Role | Can |
|---|---|
| Guest | Look at the Dashboard and the Heating page |
| User | Run the house: temperatures, schedules, zones, holidays, holds, heating on or off, switching actuators, exporting the configuration |
| Admin | Everything, plus the accounts, the controller's settings, discovery, actuator kinds and importing a configuration |

Swagger UI needs an Admin session for the OpenAPI document it loads. Sign in on the frontend first, then open Swagger
on the same host name: the cookie is shared across ports.

Google, GitHub and Facebook stay off until their id and secret are in `.env`. How to register the app with each one,
and the redirect address to give it, is in the [Accounts README](src/modules/Accounts/README.md#setting-a-provider-up).

### 3. Run the Api or Worker from your IDE (optional)

Start the infrastructure, then run the app locally against it:

```shell
docker compose up -d postgres rabbitmq redis seq loki otel-collector tempo prometheus grafana
```

Locally, the Home Assistant token, the RabbitMQ credentials and the database connection string come from
[user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), never from a committed file. Set them
once per project, with the values from `.env`:

```shell
cd src
for project in Api Worker; do
  dotnet user-secrets set "HomeAssistant:Token" "<token>" --project $project
  dotnet user-secrets set "RabbitMq:UserName" "<RABBITMQ_USER>" --project $project
  dotnet user-secrets set "RabbitMq:Password" "<RABBITMQ_PASSWORD>" --project $project
  dotnet user-secrets set "ConnectionStrings:Postgres" \
    "Host=localhost;Port=5432;Database=<POSTGRES_DB>;Username=<POSTGRES_USER>;Password=<POSTGRES_PASSWORD>" --project $project
done
```

Then run with the `http` or `https` profile (`dotnet run --project Api`, or from Rider / Visual Studio).
The browser opens on Swagger. In Development:

- Logs go to the console and straight to Seq (`http://localhost:5341`).
- Metrics are also served directly at http://localhost:9464/metrics (Api) and http://localhost:9465/metrics (Worker).
- To send logs, traces and metrics to the collector instead, add `"OtlpEndpoint": "http://localhost:4317"` to the
  `Observability` section of `appsettings.Development.json`. Logs then reach Seq through the collector, and Loki
  too, never straight from the app.

### 4. Build and test

```shell
cd src
dotnet build HomelabPlatform.slnx
dotnet test HomelabPlatform.slnx
```

Warnings are errors, and StyleCop and the .NET analyzers run on every build.

**Logging** goes through source-generated `[LoggerMessage]` methods, never `logger.LogInformation(...)` directly
(CA1848 fails the build; tests are exempt). Each project keeps its messages in one class at its root, named after
the project: `HeatingLog`, `WorkerLog`, `RabbitMqAdapterLog`, … Add a method there and call it as an extension:

```csharp
[LoggerMessage(LogLevel.Information, "Heating zone {ZoneId} '{Zone}' added")]
public static partial void ZoneAdded(this ILogger logger, int zoneId, string zone);

logger.ZoneAdded(row.Id, row.Name);
```

**Errors** are thrown through each project's `Throw` class, never `throw new ...`, and listed with a code and a
description pattern in its `Error` class. The Api answers them as Problem Details with the `code`. See
[ErrorReporting](src/libs/ErrorReporting/README.md).

## URLs

| Service | URL | Login | Notes |
|---|---|---|---|
| Frontend (Docker) | http://localhost:8080 | `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env` | nginx serving the React build |
| Frontend (dev server) | http://localhost:5173 | | `npm run dev` in `frontend/` |
| Api / Swagger UI (Docker) | http://localhost:5080/swagger | `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env` (sign in on the frontend) | Port 5000 is taken on macOS by AirPlay Receiver. The OpenAPI document needs an Admin session |
| Api / Swagger UI (IDE, `http`) | http://localhost:5114/swagger | | |
| Api / Swagger UI (IDE, `https`) | https://localhost:7292/swagger | | |
| OpenAPI document | `<api>/openapi/v1.json` | | |
| Grafana | http://localhost:3000 | `admin` / `admin` | Asks for a new password on first login. Dashboard: **Homelab services** |
| Prometheus | http://localhost:9091 | | Scrapes the collector every 30 s, keeps 15 days (at most 1 GB) |
| Seq | http://localhost:5341 | | No authentication |
| Loki | (no host port) | | Browse logs in Grafana → Explore → **Loki** |
| RabbitMQ management | http://localhost:15672 | `RABBITMQ_USER` / `RABBITMQ_PASSWORD` from `.env` | AMQP on `localhost:5672` |
| Postgres | `localhost:5432` | `POSTGRES_USER` / `POSTGRES_PASSWORD` from `.env` | Database `POSTGRES_DB` |
| OTLP (collector) | `localhost:4317` (gRPC), `localhost:4318` (HTTP) | | Where apps send logs, traces and metrics |
| Api metrics (IDE only) | http://localhost:9464/metrics | | Prometheus format, Development only |
| Worker metrics (IDE only) | http://localhost:9465/metrics | | Prometheus format, Development only |

Tempo has no host port: browse traces in Grafana → Explore → **Tempo**. Redis (container `homelab-redis`) has none
either: `docker exec homelab-redis redis-cli --scan` lists the cached readings.

## Configuration

Settings live in `appsettings.json` / `appsettings.Development.json` of each app. Anything can be overridden with
an environment variable, using `__` for nesting (e.g. `Observability__SeqUrl`).

| Section | What it configures |
|---|---|
| `HomeAssistant` | Base URL, token (`${HOME_ASSISTANT_API_KEY}`), timeouts, retries, optional logical sensor → entity id map |
| `ConnectionStrings:Postgres` | The database. Docker Compose builds it from `.env`; locally it is a user secret |
| `ConnectionStrings:Redis` (Api) | Where the latest sensor readings are cached (`redis:6379` in Docker). Not set: they are cached in memory only |
| `SensorPolling` (Worker) | Poll interval (default 300 s: changes are pushed, the poll is a safety net), and whether to log every device at startup |
| `ActuatorDiscovery` (Worker) | `IntervalMinutes` between two switch discovery runs (default 60) |
| `HeatingController` (Worker) | `IntervalSeconds` between two heating controller runs (default 60) |
| `SensorDiscovery` (Worker) | `IntervalMinutes` between two discovery runs (default 60) |
| `Accounts` (Api) | The first admin (`Admin:Email`, `Admin:Password`) and the Google, GitHub and Facebook apps (`ClientId`, `ClientSecret`). Docker Compose sets them from `ADMIN_EMAIL`, `ADMIN_PASSWORD`, `GOOGLE_CLIENT_ID`, … in `.env`. See the [Accounts README](src/modules/Accounts/README.md#settings) |
| `Cors:AllowedOrigins` (Api) | Origins allowed to call the Api and its SignalR hub: the Vite dev server. The frontend container needs none, its nginx proxies the Api |
| `RabbitMq` | Broker `Host`, `Port`, `UserName`, `Password` (Docker Compose sets them from `.env`) |
| `Serilog` | Log levels (`MinimumLevel`, `Override`) |
| `Observability` | `ServiceName`, `SeqUrl`, `SeqApiKey`, `OtlpEndpoint`, `PrometheusPort` |

In Docker, `docker-compose.yml` points the apps at the collector (`http://otel-collector:4317`), which forwards logs
to Seq and Loki, and
sets `OTEL_METRIC_EXPORT_INTERVAL=30000`, matching Prometheus's 30 s scrape: nothing in the platform changes faster.
Set `HOME_ASSISTANT_URL` in `.env` to Home Assistant's LAN address, so the containers reach it directly instead of
through the public hostname (see `.env.example`).

## Observability

- **Logs**: Api and Worker → OTLP → collector → **Loki** (Grafana) and **Seq**, both with the same events. An event
  logged during a request or a message carries its trace id, so a log line leads to its trace and back (see below).
  The Worker logs each reading it publishes at Debug, so set `Serilog:MinimumLevel:Override:Worker` to `Debug` to see them.
  Polly logs only retries and failures (`Polly` is at `Warning`), not every call.
- **Metrics**: Api and Worker → OTLP → collector → Prometheus → Grafana. The **Homelab services** dashboard
  covers incoming requests, outgoing HTTP calls and the .NET runtime.
- **Traces**: Api and Worker → OTLP → collector → Tempo → Grafana. A sensor message is one trace: the Worker's
  `publish sensors:reading.…` span and the Api's `deliver` span. In Grafana → Explore → Tempo, query
  `{resource.service.name="Worker"} >> {resource.service.name="Api"}`.

**Retention.** Prometheus keeps 15 days or 1 GB (its `command` in `docker-compose.yml`), Loki 14 days
(`docker/loki/loki.yaml`); Tempo keeps its default. Seq keeps everything until told otherwise: set a policy once in
Seq → Settings → Data, e.g. delete events older than 14 days. Docker keeps at most 3 × 10 MB of console output per
container.

**Seq and Loki side by side.** Both get every log event from the collector. To stop sending to one of them, remove
its exporter (`otlp_http/seq` or `otlp_http/loki`) from the `logs` pipeline in `docker/otel-collector/config.yaml`;
nothing in the code changes.

The collector config is in `docker/otel-collector/config.yaml`, Prometheus in `docker/prometheus/prometheus.yml`,
Tempo in `docker/tempo/tempo.yaml`, Loki in `docker/loki/loki.yaml`, and Grafana's data sources and dashboards under
`docker/grafana/`.
To change the dashboard, edit it in Grafana, export its JSON and save it over
`docker/grafana/dashboards/homelab-services.json`. UI edits are lost when Grafana restarts.

### Checking traces in Tempo

Tempo has no host port. Browse it through Grafana, where it is already a data source:

1. Open http://localhost:3000 and sign in.
2. Go to **Explore** and pick **Tempo** as the data source.
3. Use **Search** to filter by service (`Api`, `Worker`), span name, duration or status, or **TraceQL** to write a
   query. Click a trace id to see its spans, and a span to see its attributes (route, status code, the Home
   Assistant URL called, the RabbitMQ routing key).

| What | TraceQL |
|---|---|
| Everything from the Api | `{resource.service.name="Api"}` |
| Everything from the Worker | `{resource.service.name="Worker"}` |
| Sensor messages, Worker to Api | `{resource.service.name="Worker"} >> {resource.service.name="Api"}` |
| Failed spans | `{status=error}` |
| Slow Api requests | `{resource.service.name="Api" && kind=server && duration > 500ms}` |
| Calls to Home Assistant | `{resource.service.name="Worker" && kind=client}` |

**From a log line**: in Grafana → Explore → **Loki**, open a log line and click **View trace** next to its
`trace_id`. From Seq, copy the event's trace id and paste it into Tempo's TraceQL box.

**From a span to its logs**: in a trace, a span's **Logs for this span** button opens its service's log lines for
that trace in Loki.

**From the terminal**: run curl inside Tempo's network namespace.

```shell
# Recent traces from the Worker
docker run --rm --network container:tempo curlimages/curl -s \
  'localhost:3200/api/search?tags=service.name%3DWorker&limit=10'

# One trace by id
docker run --rm --network container:tempo curlimages/curl -s 'localhost:3200/api/v2/traces/<traceId>'
```

Traced: incoming Api requests, outgoing HTTP calls to Home Assistant, RabbitMQ publish and deliver. Database calls
are not traced.

If no traces appear:

- From the IDE, the apps only send to the collector once `"OtlpEndpoint": "http://localhost:4317"` is in the
  `Observability` section of `appsettings.Development.json`. In Docker it is already set.
- Check the time range at the top right of Explore (it starts at the last hour).
- Check the containers run: `docker compose ps otel-collector tempo`.

### Checking logs in Loki

In Grafana → Explore → **Loki**, pick a service in the label browser, or write LogQL. Every property of an event
(`SensorId`, `ZoneId`, …) is kept as a field you can filter on after the `|`:

| What | LogQL |
|---|---|
| Everything from the Worker | `{service_name="Worker"}` |
| Warnings and errors | `{service_name=~"Api\|Worker"} \| severity_text=~"Warning\|Error\|Fatal"` |
| One sensor | `{service_name="Worker"} \| SensorId="office-thermometer-temperature"` |
| Lines of one trace | `{service_name="Api"} \| trace_id="<traceId>"` |
| Text search | `{service_name="Worker"} \|= "boiler"` |

## Messaging

The Worker publishes to the `sensors` exchange in RabbitMQ; the Api consumes from its own queues. See the
RabbitMQ management UI (http://localhost:15672) → Queues:

| Queue | Holds |
|---|---|
| `api.sensor-readings`, `api.sensor-status` | Messages waiting for the Api |
| `….retry` | Failed messages waiting for their next attempt |
| `….dlq` | Messages that failed every attempt: inspect, then move or purge them |

## Sensors

The Worker discovers the temperature sensors of Home Assistant at startup and every hour, stores them in Postgres
(`temperature_sensors`), and polls the enabled ones. New sensors are enabled automatically; sensors that disappear
are flagged `missing`, never deleted. `GET /api/v1/sensors` lists them with their current values, and
`POST /api/v1/sensors/discover` runs discovery on demand. See the
[SensorCatalog README](src/modules/SensorCatalog/README.md).

## Heating

Zones, levels, weekly programs, holidays and manual holds/boosts live in Postgres and are set through
`/api/v1/heating/…`. The Worker's controller switches the boiler from them every minute; what it decided and why is
at `GET /api/v1/heating/status`. Heating starts **off**: the controller then leaves the relay alone unless a zone
falls below the frost floor (5 °C). Turn it on with `PUT /api/v1/heating/enabled` (User or Admin; the Heating page has the switch); the controller's tuning is `PUT /api/v1/heating/settings` (Admin). The whole configuration can be
exported to a JSON file and imported on another machine from the Settings panel (`/api/v1/settings/export`,
`/api/v1/settings/import`); the import keeps the target's heating on or off as it was. See the
[Heating README](src/modules/Heating/README.md).

## Troubleshooting

| Symptom | Cause / fix |
|---|---|
| `NETSDK1045: The current .NET SDK does not support targeting .NET 11.0` | The `dotnet` on your PATH is older than 11. Install SDK 11 or call it by path (e.g. `~/.dotnet/dotnet`) |
| `address already in use` on port 5000 | macOS AirPlay Receiver. The compose file already uses 5080 |
| `container name "/seq" is already in use` | A container with that name exists outside this compose project. Remove it (`docker rm seq`) or rename the service |
| Swagger: `Failed to fetch /openapi/v1.json` | Open Swagger on the https URL, or make sure `UseHttpsRedirection` runs before Swagger in `Program.cs` |
| Home Assistant calls return 401 | Token missing or wrong: check `.env` (Docker) or user secrets (IDE) |
| Every Api call answers 401 or 403 | Not signed in (401), or the account has no role yet (403): an admin gives it one on the Users page |
| No admin to sign in with | `ADMIN_EMAIL` / `ADMIN_PASSWORD` were empty at the first start, or the password was under 10 characters (the Api logs why). Set them in `.env` and restart the Api: it only acts while nobody is an admin |
| A provider's button is missing | Its id or secret is empty in `.env`. Restart the Api with `--build` after setting it |
| A provider says the redirect address does not match | The address registered with the provider must be exactly `<address in the browser>/api/v1/auth/signin-<provider>`. See the [Accounts README](src/modules/Accounts/README.md#setting-a-provider-up) |
| Swagger: `Failed to fetch /openapi/v1.json` (403 or 401) | Sign in as an Admin on the frontend first, same host name |
| No metrics in Grafana | Check http://localhost:9091/targets: the `otel-collector` target must be **UP** |
