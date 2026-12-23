# Architecture

This page explains how the Homelab Platform is built: what runs where, which project does what, how the projects
depend on each other, and how data moves through the system. Read it before changing code that crosses a project
boundary. For setup and URLs, see the [main README](../../README.md); for error codes, see [errors.md](errors.md).

## Contents

1. [What the platform does](#what-the-platform-does)
2. [System context](#system-context)
3. [Runtime view: containers](#runtime-view-containers)
4. [Solution layout](#solution-layout)
5. [Project dependencies](#project-dependencies)
6. [Modules](#modules)
7. [Libraries](#libraries)
8. [Hosts: Api and Worker](#hosts-api-and-worker)
9. [Key flows](#key-flows)
10. [Data model](#data-model)
11. [Messaging](#messaging)
12. [Resilience](#resilience)
13. [Error handling](#error-handling)
14. [Authentication and authorization](#authentication-and-authorization)
15. [Observability](#observability)
16. [Configuration and secrets](#configuration-and-secrets)
17. [Frontend](#frontend)
18. [Testing](#testing)
19. [Conventions](#conventions)
20. [Adding things](#adding-things)
21. [Known limitations](#known-limitations)

## What the platform does

The platform sits next to a Home Assistant instance on the home network and adds what Home Assistant does not do
the way we want:

- **Sensors.** It finds the temperature sensors in Home Assistant, keeps a catalog of them, polls them, cleans up
  glitches (such as a sudden `0 °C`), and pushes every reading live to a dashboard.
- **Actuators.** It finds the switches in Home Assistant and lets you turn them on and off. One of them is the
  boiler relay.
- **Heating.** It runs a multi-zone heating controller: zones with their own sensors, named temperature levels,
  weekly programs, holidays, manual holds and boosts. Every minute it decides whether the boiler should run and
  switches the relay.

Home Assistant stays the only thing that talks to the devices. The platform reads states and calls services
through Home Assistant's REST and WebSocket APIs.

## System context

```mermaid
flowchart LR
    user([Person in the house])
    idp[(Google, GitHub,<br/>Facebook)]
    subgraph platform[Homelab Platform]
        frontend[Frontend<br/>React dashboard]
        api[Api<br/>ASP.NET Core]
        worker[Worker<br/>.NET background host]
    end
    ha[(Home Assistant)]
    devices[[Thermometers, relays,<br/>other devices]]

    user -- browser --> frontend
    api -- "optional sign-in" --> idp
    frontend -- REST + SignalR --> api
    api -- REST + WebSocket --> ha
    worker -- REST + WebSocket --> ha
    ha -- "Zigbee, Wi-Fi, …" --> devices
```

| Actor | Role |
|---|---|
| Person | Signs in, looks at temperatures, sets the heating up, switches things by hand, as far as their role allows |
| Frontend | Single-page app; never talks to Home Assistant directly |
| Api | Answers the frontend: sign-in and accounts, catalogs, heating setup, history, manual switching; pushes live readings |
| Google, GitHub, Facebook | Optional: sign people in. Each is used only when it is set up |
| Worker | Does the scheduled work: polling, discovery, the heating controller |
| Home Assistant | The source of truth for device states, and the only way to switch a device |

## Runtime view: containers

Everything runs in Docker Compose (`docker-compose.yml`). The Api and the Worker are two separate processes built
from the same solution; they share the database and talk to each other only through RabbitMQ.

```mermaid
flowchart TB
    browser([Browser])

    subgraph compose[Docker Compose]
        frontend["frontend<br/>nginx + React build<br/>:8080"]
        api["api<br/>:5080"]
        worker["worker"]
        postgres[("postgres<br/>:5432")]
        rabbit[["rabbitmq<br/>:5672 / :15672"]]
        redis[("redis<br/>latest readings")]
        seq["seq<br/>logs :5341"]
        loki["loki<br/>logs"]
        otel["otel-collector<br/>:4317 / :4318"]
        tempo["tempo<br/>traces"]
        prom["prometheus<br/>:9091"]
        grafana["grafana<br/>:3000"]
    end

    ha[(Home Assistant)]

    browser --> frontend
    frontend -- "/api, /hubs (proxied)" --> api
    api --> postgres
    worker --> postgres
    worker -- "publish sensors exchange" --> rabbit
    rabbit -- "consume api.* queues" --> api
    api --> redis
    api --> ha
    worker --> ha
    api -- OTLP --> otel
    worker -- OTLP --> otel
    otel --> tempo
    otel --> prom
    otel --> loki
    otel --> seq
    grafana --> loki
    grafana --> tempo
    grafana --> prom
```

- **nginx** in the frontend container serves the built app and proxies `/api/` and `/hubs/` to the Api, so the
  browser sees one origin and needs no CORS (and the sign-in cookie is the same origin's). It passes `Host` with the
  port and `X-Forwarded-Proto` / `X-Forwarded-Host` on, so the Api knows the address the browser used. It gzips text responses, the Api's JSON included. The Vite dev server (`:5173`) is the only origin listed in
  `Cors:AllowedOrigins`.
- **Postgres** holds the catalogs, all heating data and the accounts. Both hosts apply pending EF Core migrations at startup.
- **RabbitMQ** carries sensor readings from the Worker to the Api. Nothing else goes through it today.
- **Redis** holds the Api's cache of the latest reading of each sensor (see [Sensor reading cache](#sensor-reading-cache)).
  Memory only, no persistence: it is a cache, refilled by the Worker's next poll (5 minutes) or sooner by a change.
- The **OpenTelemetry Collector** receives logs, traces and metrics and fans them out: logs to **Loki** and **Seq**,
  traces to **Tempo**, metrics to **Prometheus**. **Grafana** shows all three, with links between a log line and its
  trace; Seq has the same logs, for searching by any property.

## Solution layout

```
src/
├── HomelabPlatform.slnx          one solution, three folders: Libs, Modules, Tests
├── Directory.Build.props         net11.0, nullable, analyzers, warnings as errors
├── Directory.Packages.props      central package versions
├── Api/                          host: HTTP API, SignalR hub, RabbitMQ consumers
├── Worker/                       host: polling, discovery, heating controller
├── Persistence/                  EF Core DbContext, entities, configurations, migrations
├── modules/                      business capabilities
│   ├── HomeAssistantBridge.Abstractions/   contracts for talking to Home Assistant
│   ├── HomeAssistantBridge/                the Home Assistant adapter (REST + WebSocket)
│   ├── SensorCatalog/                      temperature sensors kept in the database
│   ├── Accounts/                           sign-in, roles and the access policies
│   ├── Actuators/                          switches kept in the database
│   └── Heating/                            zones, schedules, the controller
├── libs/                         technical building blocks, no business knowledge
│   ├── ErrorReporting/                     error codes and coded exceptions
│   ├── ConfigurationPlaceholders/          ${ENV_VAR} in appsettings
│   ├── LoggingAndTelemetry/                Serilog, metrics, tracing
│   ├── RabbitMqAdapter/                    publish / consume JSON over RabbitMQ
│   ├── RabbitMqAdapter.Reliability/        retries, DLQ and circuit breakers on top
│   └── Messaging.Sensors/                  the sensor messages and their routing
├── tests/                        one test project per project under test
└── docs/                         this page, errors.md
frontend/                         React + Material UI + Vite
docker/                           collector, Prometheus, Tempo and Grafana config
docker-compose.yml                the whole stack
```

The split follows one rule: **libs** know nothing about homes, sensors or heating (except `Messaging.Sensors`,
which is only message contracts); **modules** hold the business capabilities; **hosts** (Api, Worker) only wire
modules together and expose them.

## Project dependencies

Arrows point from a project to what it references. There are no cycles, and nothing references a host.

```mermaid
flowchart TB
    subgraph hosts[Hosts]
        Api
        Worker
    end

    subgraph modules[Modules]
        Heating
        Actuators
        Accounts
        SensorCatalog
        HAB[HomeAssistantBridge]
        HABA[HomeAssistantBridge.Abstractions]
    end

    Persistence

    subgraph libs[Libraries]
        ErrorReporting
        ConfigurationPlaceholders
        LoggingAndTelemetry
        MessagingSensors[Messaging.Sensors]
        RabbitReliability[RabbitMqAdapter.Reliability]
        RabbitMqAdapter
    end

    Api --> HAB & Heating & Actuators & SensorCatalog & Accounts
    Api --> ConfigurationPlaceholders & LoggingAndTelemetry & MessagingSensors & RabbitReliability & ErrorReporting
    Worker --> HAB & Heating & Actuators & SensorCatalog
    Worker --> ConfigurationPlaceholders & LoggingAndTelemetry & MessagingSensors & RabbitReliability

    Heating --> Persistence & HABA & ErrorReporting
    Actuators --> Persistence & HABA & ErrorReporting
    Accounts --> Persistence & ErrorReporting
    SensorCatalog --> Persistence & HABA
    HAB --> HABA
    HABA --> ErrorReporting
    Persistence --> ErrorReporting
    ConfigurationPlaceholders --> ErrorReporting

    MessagingSensors --> RabbitMqAdapter
    RabbitReliability --> RabbitMqAdapter
```

Points worth noticing:

- **Business modules depend on the Home Assistant *abstractions*, never on the adapter.** `Heating`,
  `Actuators` and `SensorCatalog` use `ISensorReader`, `ISwitchController` and `IDeviceCatalog`. Only the hosts
  reference `HomeAssistantBridge` and call `AddHomeAssistantBridge()`. Tests swap in fakes the same way.
- **`Accounts` knows nothing about Home Assistant.** It needs only `Persistence` and `ErrorReporting`. It is the one
  module that the Api alone uses: the Worker has no sign-in.
- **Modules do not reference each other.** `Heating` needs the boiler actuator and the zones' sensors, but reads
  them straight from the shared `HomelabDbContext` (`Actuators`, `TemperatureSensors`) instead of calling the
  other modules. The shared database is the integration point between modules.
- **The Api and Worker never call each other.** The only runtime link is RabbitMQ (Worker → Api) and the shared
  database.

## Modules

Each module is a class library with one `ServiceCollectionExtensions` class that registers it, a public interface
per capability, internal implementations, and its own `README.md`.

### HomeAssistantBridge.Abstractions

The contracts the rest of the platform uses to talk to Home Assistant. No implementation and no HTTP.

| Type | Purpose |
|---|---|
| `ISensorReader` | Current value of one or many sensors, and history over a period |
| `ISwitchController` | Read and set the state of `switch.*` entities |
| `IDeviceCatalog` | Every device with its entities and area |
| `ISensorEntityMap` | Maps a logical sensor id (e.g. `office-temperature`) to a Home Assistant entity id; there can be several |
| `SensorId`, `SensorReading`, `SensorStatus`, `HistoryPoint`, `Device`, `SwitchState` | The data those return |
| `SensorReadException` | Every Home Assistant failure, with a `Failure` kind (`NotConfigured`, `NotFound`, `Unauthorized`, `Transient`, `InvalidResponse`) and an error `Code` |

**Why logical ids?** The rest of the platform never sees a Home Assistant entity id in its logic. If a sensor is
replaced and gets a new entity id, only the mapping changes.

### HomeAssistantBridge

The adapter that implements the abstractions. Details: [its README](../modules/HomeAssistantBridge/README.md).

```mermaid
flowchart LR
    consumer([ISensorReader consumer])
    plausible[PlausibleSensorReader]
    reader[HomeAssistantSensorReader]
    maps[(ISensorEntityMap<br/>config + catalog)]
    client[HomeAssistantClient<br/>REST + resilience]
    ws[HomeAssistantWebSocketClient<br/>one shared connection]
    devices[HomeAssistantDeviceCatalog]
    switches[HomeAssistantSwitchController]
    ha[(Home Assistant)]

    consumer --> plausible --> reader
    reader --> maps
    reader --> client
    switches --> client
    devices --> ws
    client -- "/api/…" --> ha
    ws -- "/api/websocket" --> ha
```

| Class | Responsibility |
|---|---|
| `HomeAssistantClient` | Typed `HttpClient` over the REST API, with the standard resilience handler (timeouts, retries, circuit breaker). Turns every HTTP failure into a coded `SensorReadException` |
| `HomeAssistantSensorReader` | Resolves logical ids to entity ids, reads one state each (fewer than 16 entities) or all states at once (16 or more), reads history |
| `PlausibleSensorReader` | Decorator registered as `ISensorReader`. Catches implausible jumps, asks Home Assistant to refresh the sensor, re-reads, and stands in the last good value while it decides. State is in `SensorPlausibility` (a singleton, per process) |
| `HomeAssistantSwitchController` | Reads switch states and calls `switch.turn_on` / `turn_off` |
| `HomeAssistantWebSocketClient` | One long-lived WebSocket connection, authenticated once, for registry commands that REST does not offer. Reconnects on demand |
| `HomeAssistantDeviceCatalog` | Joins the device, entity and area registries with the current states into `Device` objects |
| `HomeAssistantHealthCheck` | `GET /api/`; reports the failure kind and the error code when unhealthy |
| `HaStateMapper` | Maps Home Assistant's JSON state into `SensorReading` |

### Accounts

Who may use the platform. Details: [its README](../modules/Accounts/README.md). See also
[Authentication and authorization](#authentication-and-authorization).

| Interface / class | Responsibility |
|---|---|
| `IAccounts` | Register, sign in and out with a password; start and finish a sign-in with Google, GitHub or Facebook; read the signed-in account |
| `IUserAdministration` | For admins: list accounts, set an account's role, delete it. Refuses your own account and the last admin |
| `Policies` | The three authorization policies (`Viewer`, `Operator`, `Administrator`), the one place that says which role may do what |
| `AdminBootstrapper` | At startup, while there is no admin, makes the account of `ADMIN_EMAIL` one |
| `AddAccounts()` | Identity, the cookie, the providers that are set up, the policies (Api only) |

### SensorCatalog

The temperature sensors the platform knows about, kept in `temperature_sensors`. Details:
[its README](../modules/SensorCatalog/README.md).

- `ISensorCatalog.DiscoverAsync` lists Home Assistant's devices (`IDeviceCatalog`), keeps the temperature
  entities, adds new ones as **enabled**, and flags the ones that disappeared as **missing** (never deletes them,
  because heating zones refer to them).
- `ListAsync` returns the catalog with current values (through `ISensorReader`, which in the Api is served from the
  [sensor reading cache](#sensor-reading-cache)); `GetPolledSensorIdsAsync` returns
  what the Worker should poll: enabled and not missing.
- `CatalogSensorEntityMap` is an `ISensorEntityMap`, so every discovered sensor can be read by its logical id
  without being configured by hand.
- `AddSensorCatalog()` registers the services (Api); `AddSensorDiscovery()` adds the hourly
  `SensorDiscoveryService` (Worker).

### Actuators

The switches the platform drives, kept in `actuators`. Details: [its README](../modules/Actuators/README.md).

- `IActuatorCatalog`: discover switches (same add / flag-missing rules as sensors), list them with their live state,
  set an actuator's **kind** (e.g. `Boiler`), and switch it on or off.
- `AddActuators()` (Api) and `AddActuatorDiscovery()` (Worker, adds the hourly `ActuatorDiscoveryService`).

### Heating

The heating system. Details, including every rule and setting: [its README](../modules/Heating/README.md).

| Interface / class | Responsibility |
|---|---|
| `IHeatingSetup` | Global settings (on/off, boiler, time zone, controller tuning), the four levels, targets and status read-outs |
| `IHeatingZones` | Zones: name, sensors, minimum temperature, own level temperatures, weekly program, hold, boost |
| `IHeatingHolidays` | Holidays and away periods, for one zone or all |
| `ISettingsTransfer` | Export the whole configuration as a JSON file and import it, all or nothing |
| `TargetResolver` | Pure function: a zone's target now. First match wins: heating off → hold/boost → holiday → weekly program → Frost |
| `BoilerDecision` | Pure function: given every zone's temperature and target, should the boiler run, and why. Hysteresis, minimum on/off times, maximum run time, the frost and minimum-temperature guards |
| `HeatingController` | One run: read, resolve, decide, drive the relay, save the outcome to `heating_status` / `heating_zone_status` |
| `HeatingControllerService` | Runs the controller at startup and every `HeatingController:IntervalSeconds` (Worker only) |

The logic is split so the decisions (`TargetResolver`, `BoilerDecision`) are pure and tested without a database or
Home Assistant; `HeatingController` only gathers inputs and applies the result.

## Libraries

| Library | What it gives | Used by |
|---|---|---|
| [ErrorReporting](../libs/ErrorReporting/README.md) | `ErrorDefinition` (code + message pattern), `CodedException`, `NotFoundException`, `ValidationException` | Every project that throws on purpose, and the Api's error handler |
| [ConfigurationPlaceholders](../libs/ConfigurationPlaceholders/README.md) | `${ENV_VAR}` inside appsettings values, resolved at read time | Both hosts (`AddEnvironmentPlaceholders()`) |
| [LoggingAndTelemetry](../libs/LoggingAndTelemetry/README.md) | `AddSerilogLogging()`, `AddMetrics()`, `AddTracing()`: Serilog to the console and to OTLP (or straight to Seq without a collector), OpenTelemetry to OTLP and Prometheus | Both hosts |
| [RabbitMqAdapter](../libs/RabbitMqAdapter/README.md) | `IMessagePublisher`, `IMessageHandler<T>`, topic exchanges, durable queues with a DLQ each, trace propagation | Messaging.Sensors, Reliability, both hosts |
| [RabbitMqAdapter.Reliability](../libs/RabbitMqAdapter.Reliability/README.md) | Consumer retries through a `.retry` queue, give up to the DLQ, consumer circuit breaker; publisher retries and circuit breaker | Both hosts |
| [Messaging.Sensors](../libs/Messaging.Sensors/README.md) | `SensorReadingMessage`, `SensorStatusChangedMessage`, `SensorTopics` (exchange and routing keys), publish helpers | Worker (publishes), Api (consumes) |

## Hosts: Api and Worker

Both hosts start the same way: environment placeholders, logging, metrics, tracing, then the modules. What
differs is what they run.

| Registration | Api | Worker |
|---|:---:|:---:|
| `AddHomeAssistantBridge()` | ✓ | ✓ |
| `AddPersistence()` (+ `DatabaseMigrator`) | ✓ | ✓ |
| `AddSensorCatalog()` | ✓ | via `AddSensorDiscovery()` |
| `AddActuators()` | ✓ | via `AddActuatorDiscovery()` |
| `AddAccounts()` (+ forwarded headers, authentication, authorization) | ✓ | |
| `AddHeating()` | ✓ | via `AddHeatingController()` |
| RabbitMQ | 2 reliable consumers | publisher with reliability |
| `AddSensorReadingCache()` (HybridCache + Redis) | ✓ | |
| `AddPolledSensorReadings()` (the poller's readings, in memory) | | ✓ |
| Controllers, SignalR hub, Problem Details | ✓ | |
| Health check `HomeAssistant` | | ✓ |

### Background work

| Service | Host | Runs | Does |
|---|---|---|---|
| `DatabaseMigrator` | both | once at startup, before the others | Applies pending EF Core migrations |
| `SensorWatcher` | Worker | from startup, continuously | Subscribes to state changes of the enabled sensors over Home Assistant's WebSocket and publishes each reading as it changes. Checks the list every minute and subscribes again when it changes; after a dropped connection it watches again in 15 s |
| `BackgroundWorker` | Worker | at startup, then every `SensorPolling:IntervalSeconds` (300 s) | Logs health (and optionally every device), polls the enabled sensors as a safety net for changes missed while the WebSocket was down, publishes readings and status changes |
| `SensorDiscoveryService` | Worker | at startup, then every `SensorDiscovery:IntervalMinutes` (60) | Syncs the sensor catalog with Home Assistant |
| `ActuatorDiscoveryService` | Worker | at startup, then every `ActuatorDiscovery:IntervalMinutes` (60) | Syncs the actuator catalog with Home Assistant |
| `HeatingControllerService` | Worker | at startup, then every `HeatingController:IntervalSeconds` (60) | Runs the heating controller |
| `RabbitMqConsumer<SensorReadingMessage, …>` | Api | per message | Caches the reading, and pushes it to browsers over SignalR |
| `RabbitMqConsumer<SensorStatusChangedMessage, …>` | Api | per message | Logs the status change |

Every loop catches its own failures and tries again on the next tick: Home Assistant or the database being down
never stops a host.

### HTTP API

All routes are under `/api/v1`. Swagger UI is at `/swagger`, the OpenAPI document at `/openapi/v1.json` (admins
only). Every route needs a signed-in, approved account unless the table says *anyone*. The policies are explained in
[Authentication and authorization](#authentication-and-authorization): `Viewer` is any role, `Operator` is User and
Admin, `Administrator` is Admin.

| Controller | Routes | Policy | Backed by |
|---|---|---|---|
| `AuthController` | `GET auth/me`, `GET auth/providers`, `POST auth/register`, `POST auth/login`, `POST auth/logout`, `GET auth/external/{provider}`, `GET auth/external/callback` | anyone | `IAccounts` |
| `UsersController` | `GET users`, `PUT users/{id}/role`, `DELETE users/{id}` | Administrator | `IUserAdministration` |
| `DevicesController` | `GET devices` | Operator | `IDeviceCatalog` |
| `SensorsController` | `GET sensors`, `GET sensors/{id}/history?hours=` | Viewer | `ISensorCatalog`, `ISensorReader` |
| | `POST sensors/discover` | Administrator | |
| `ActuatorsController` | `GET actuators`, `PUT actuators/{id}/state` | Operator | `IActuatorCatalog` |
| | `POST actuators/discover`, `PUT actuators/{id}/kind` | Administrator | |
| `HeatingController` | `GET heating/settings`, `GET heating/levels`, `GET heating/targets`, `GET heating/status` | Viewer | `IHeatingSetup` |
| | `PUT heating/enabled` (heating on or off), `PUT heating/levels` | Operator | |
| | `PUT heating/settings` (the controller's tuning) | Administrator | |
| `HeatingZonesController` | `GET heating/zones`, `GET heating/zones/{id}` | Viewer | `IHeatingZones` |
| | `POST heating/zones`, `PUT`/`DELETE heating/zones/{id}`, `PUT …/program`, `PUT …/hold`, `PUT …/boost`, `DELETE …/override` | Operator | |
| `HeatingHolidaysController` | `GET heating/holidays` | Viewer | `IHeatingHolidays` |
| | `POST heating/holidays`, `PUT`/`DELETE heating/holidays/{id}` | Operator | |
| `SettingsTransferController` | `GET settings/export` | Operator | `ISettingsTransfer` |
| | `POST settings/import` | Administrator | |
| `SensorsHub` (SignalR) | `/hubs/sensors`, event `reading` | Viewer | fed by `SensorReadingBroadcaster` |

Controllers hold no logic: they call one module interface and map the result to a response model
(`Api/Mappers`, `Api/Models`).

### Sensor reading cache

The Worker already publishes every enabled sensor's reading when it changes, and all of them every 5 minutes, so
the Api does not ask Home
Assistant again for the same values. `AddSensorReadingCache()` puts `CachedSensorReader` in front of the Api's
`ISensorReader`:

```mermaid
flowchart LR
    msg[SensorReadingMessage] --> bc[SensorReadingBroadcaster] -- SetAsync --> cache[(SensorReadingCache<br/>memory, then Redis)]
    req["GET sensors<br/>(and every current reading in the Api)"] --> cr[CachedSensorReader] -- FindAsync per sensor --> cache
    cr -- "only the misses, one batch" --> inner[PlausibleSensorReader] --> ha[(Home Assistant)]
    inner -. cached too .-> cache
```

- `SensorReadingCache` wraps `HybridCache`: memory first, then Redis when `ConnectionStrings:Redis` is set. Redis
  keeps the readings across an Api restart, so the first page load after it still makes no Home Assistant call.
- A reading lives 10 minutes (two polls). If the Worker stops, readings expire and the Api reads Home Assistant
  itself again, so values are never older than that.
- History (`GetHistoryAsync`) is not cached: it is a range query that the cache could not answer.
- The Worker does not use the cache: it is the one producing the readings.

## Key flows

### 1. A sensor reading, from Home Assistant to the dashboard

```mermaid
sequenceDiagram
    autonumber
    participant W as Worker<br/>SensorWatcher
    participant C as SensorCatalog
    participant R as PlausibleSensorReader
    participant HA as Home Assistant
    participant MQ as RabbitMQ<br/>exchange "sensors"
    participant A as Api<br/>SensorReadingBroadcaster
    participant K as SensorReadingCache<br/>(memory + Redis)
    participant H as SensorsHub
    participant B as Browser

    W->>C: GetPolledSensorIdsAsync()
    C-->>W: enabled, not missing
    W->>HA: WebSocket subscribe_entities(their entity ids)
    loop each change Home Assistant pushes (the current states first)
        HA-->>W: compressed state change
        W->>R: plausibility check
        R-->>W: reading (a glitch replaced, marked Estimated)
        W->>MQ: publish reading.{sensorId}
        opt status changed since last publish
            W->>MQ: publish status.{sensorId}
        end
    end
    MQ->>A: deliver from api.sensor-readings
    A->>K: SetAsync (lives 10 min)
    A->>H: Clients.All "reading"
    H-->>B: SensorReadingUpdate
    Note over B: React Query cache updated:<br/>card value and open sparklines
```

`BackgroundWorker` publishes the same way every 5 minutes, after reading every sensor over REST: that poll catches
whatever changed while the WebSocket was down. Both go through `SensorReadingPublisher`, which also keeps each
reading for the heating controller (flow 3). `EntityStates` rebuilds each entity's full state from Home Assistant's
compressed events: `a` adds entities, `c` carries only what changed, `r` removes one.

One trace covers the publish in the Worker and the delivery in the Api, because RabbitMQ.Client propagates the
trace context in the message headers.

When the dashboard loads, `GET sensors` reads the values from that cache, not from Home Assistant (see
[Sensor reading cache](#sensor-reading-cache)).

### 2. Catching an implausible reading

```mermaid
flowchart TD
    read[Reading from Home Assistant] --> ref{Reference known?<br/>last good value, else<br/>median of history}
    ref --> jump{"More than MaxJump<br/>from the reference?"}
    jump -- no --> good[Accept, becomes the<br/>new last good value]
    jump -- yes --> seen{This report<br/>already re-read?}
    seen -- no --> refresh[Ask HA to update_entity,<br/>wait ReReadDelaySeconds,<br/>read again]
    refresh --> jump2{"New report within<br/>MaxJump of the suspect?"}
    seen -- yes --> jump2
    jump2 -- yes --> real[Real change: accept]
    jump2 -- no --> hold{"Last good value younger<br/>than HoldMinutes?"}
    hold -- yes --> est[Return last good value,<br/>marked Estimated]
    hold -- no --> unav[Return Unavailable]
```

Every consumer of `ISensorReader` (polling, the heating controller, the Api's sensor list) gets the cleaned value.
The memory of good values lives in each process.

### 3. One heating controller run

```mermaid
sequenceDiagram
    autonumber
    participant S as HeatingControllerService
    participant Ctl as HeatingController
    participant DB as Postgres
    participant R as ISensorReader<br/>(PolledSensorReader)
    participant T as TargetResolver
    participant D as BoilerDecision
    participant SW as ISwitchController
    participant HA as Home Assistant

    S->>Ctl: RunAsync() every 60 s
    Ctl->>DB: settings, levels, active holidays,<br/>zones with sensors and programs,<br/>last zone statuses, boiler status
    Ctl->>R: GetManyAsync(sensors of all zones)
    R->>R: the poller's readings, if younger than 2 polls
    opt sensors the poller did not read (disabled, or poll failing)
        R->>HA: read states, one batch
    end
    Ctl->>Ctl: zone temperature = average of fresh OK readings
    Ctl->>T: Resolve(zone) for each zone
    T-->>Ctl: target, level, source, lead, until
    Ctl->>D: Decide(settings, zones, boiler state, last switch)
    D-->>Ctl: on/off + reason, demand per zone
    alt heating on, or decision differs from the relay
        Ctl->>DB: find boiler actuator
        Ctl->>SW: GetStatesAsync(boiler)
        opt relay differs from decision
            Ctl->>SW: SetAsync(boiler, on/off)
            SW->>HA: switch.turn_on / turn_off
        end
    end
    Ctl->>DB: save heating_status + heating_zone_status
```

The controller does not read Home Assistant again for sensors the Worker already watches. In the Worker,
`AddPolledSensorReadings()` makes `PolledSensorReader` the `ISensorReader`: it serves the last readings the Worker
published (pushed on a change, or polled) while they were read less than two poll intervals (10 minutes) ago, and
reads only the other sensors from Home Assistant, in one batch. `SensorReadingPublisher` stores every published
reading in `LatestSensorReadings`; the poller itself gets the reader that goes to Home Assistant, as a keyed service.
So the controller sees exactly the values the dashboard shows, checked for plausibility once.

If Home Assistant cannot be read or the relay cannot be set, the run throws, nothing is saved, the relay keeps its
state, and the next run tries again.

### 4. Discovery

```mermaid
sequenceDiagram
    participant Svc as SensorDiscoveryService /<br/>ActuatorDiscoveryService
    participant Cat as Catalog
    participant Dev as IDeviceCatalog
    participant WS as HA WebSocket
    participant DB as Postgres

    Svc->>Cat: DiscoverAsync() hourly (or POST …/discover)
    Cat->>Dev: ListDevicesAsync()
    Dev->>WS: device, entity, area registries + states
    WS-->>Dev: registries
    Dev-->>Cat: devices with entities
    Cat->>DB: add new (enabled), update seen,<br/>flag gone as missing, un-flag returned
```

### 5. An API request that fails

```mermaid
sequenceDiagram
    participant B as Browser
    participant Ctl as Controller
    participant M as Module
    participant T as Throw
    participant EH as CodedExceptionHandler

    B->>Ctl: PUT /api/v1/heating/zones/7/hold
    Ctl->>M: HoldAsync(7, …)
    M->>T: Throw.ZoneNotFound(7)
    T--)EH: NotFoundException HEAT-0001
    EH-->>B: 404 application/problem+json<br/>{ detail, code: "HEAT-0001" }
```

### 6. Signing in with a provider

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser
    participant N as nginx
    participant A as Api<br/>AuthController
    participant P as Google / GitHub / Facebook
    participant DB as Postgres

    B->>N: GET /api/v1/auth/external/Google?returnUrl=/heating
    N->>A: same, with Host and X-Forwarded-*
    A->>A: provider set up? returnUrl allowed?
    A-->>B: 302 to the provider
    B->>P: sign in and agree
    P-->>B: 302 to /api/v1/auth/signin-google
    B->>N: GET /api/v1/auth/signin-google?code=...
    N->>A: same
    A->>P: exchange the code, read the profile
    A-->>B: 302 to /api/v1/auth/external/callback
    B->>A: GET /api/v1/auth/external/callback
    A->>DB: find the login, or create an account with no role
    A-->>B: 302 to returnUrl, Set-Cookie homelab.auth
```

A provider's answer is a browser redirect, so a failure cannot be Problem Details: the browser is sent back to
`returnUrl?loginError=...` and the login screen shows the message. Details: [Accounts README](../modules/Accounts/README.md#sign-in).

## Data model

One database, one `HomelabDbContext` in `Persistence`, snake_case names. Each module owns its tables by
convention; `Heating` also reads `temperature_sensors` and `actuators`. The diagram shows the main accounts tables;
Identity's `user_claims`, `user_tokens` and `role_claims` are in the database too and are not used.

```mermaid
erDiagram
    temperature_sensors {
        int id PK
        string logical_id UK
        string entity_id
        string name
        string area
        bool enabled
        bool missing
    }
    actuators {
        int id PK
        string logical_id UK
        string entity_id
        string name
        string kind "Boiler, Valve or null"
        bool missing
    }
    heating_zones {
        int id PK
        string name UK
        decimal minimum_temperature
    }
    heating_zone_sensors {
        int zone_id FK
        int sensor_id FK
    }
    heating_zone_valves {
        int zone_id FK
        int actuator_id FK
    }
    heating_zone_levels {
        int zone_id FK
        string level
        decimal temperature
    }
    heating_switch_points {
        int id PK
        int zone_id FK
        int days "flags"
        time time
        string level
        bool lead
    }
    heating_overrides {
        int zone_id PK
        string kind "Hold or Boost"
        decimal temperature
        timestamptz until
    }
    heating_holidays {
        int id PK
        string name
        timestamptz start
        timestamptz end
        string level
        int priority
        int zone_id FK "null = all zones"
    }
    heating_levels {
        string level PK
        decimal temperature
    }
    heating_settings {
        int id PK "always 1"
        bool enabled
        string boiler_actuator_id
        string time_zone
    }
    heating_status {
        int id PK "always 1"
        bool boiler_on
        timestamptz last_switched_at
        string reason
    }
    heating_zone_status {
        int zone_id PK
        decimal temperature
        decimal target_temperature
        string target_source
        bool lead_demand
        bool guard_demand
        bool valves_open "null = no valves"
    }

    users {
        int id PK
        string email
        string display_name
        string password_hash "null for a provider account"
        timestamptz created_at
        timestamptz last_login_at
    }
    roles {
        int id PK
        string name UK "Admin, User, Guest"
    }
    user_roles {
        int user_id FK
        int role_id FK
    }
    user_logins {
        string login_provider PK
        string provider_key PK
        int user_id FK
    }

    users ||--o{ user_roles : "has at most one"
    roles ||--o{ user_roles : "is given by"
    users ||--o{ user_logins : "connects"
    heating_zones ||--o{ heating_zone_sensors : has
    temperature_sensors ||--o{ heating_zone_sensors : "is in"
    heating_zones ||--o{ heating_zone_valves : "opens"
    actuators ||--o{ heating_zone_valves : "is the valve of"
    heating_zones ||--o{ heating_zone_levels : "overrides level"
    heating_zones ||--o{ heating_switch_points : "weekly program"
    heating_zones ||--o| heating_overrides : "hold or boost"
    heating_zones ||--o{ heating_holidays : "zone holiday"
    heating_zones ||--o| heating_zone_status : "last seen"
    heating_settings }o..o| actuators : "boiler_actuator_id = logical_id"
```

| Group | Tables | Written by | Read by |
|---|---|---|---|
| Catalogs | `temperature_sensors`, `actuators` | discovery (Worker, or on demand through the Api); the Api sets an actuator's kind | everyone |
| Heating setup | `heating_zones`, `heating_zone_sensors`, `heating_zone_valves`, `heating_zone_levels`, `heating_switch_points`, `heating_overrides`, `heating_holidays`, `heating_levels`, `heating_settings` | Api | Worker (controller), Api |
| Heating outcome | `heating_status`, `heating_zone_status` | Worker (controller) | Api (`heating/status`, `heating/targets`) |
| Accounts | `users`, `roles`, `user_roles`, `user_logins`, `user_claims`, `user_tokens`, `role_claims` | Api (sign-in, registration, the Users page, the first admin at startup) | Api |
| Cookie keys | `data_protection_keys` | Api | Api (so a restart does not sign people out) |

- **Roles are seeded** by the migration (`Admin`, `User`, `Guest`). An account with no row in `user_roles` is pending.
- **Deleting an account** removes its roles and logins with it. It never touches heating data.
- **Deleting a zone** cascades to its sensor and valve links, levels, program, override, holidays and status.
- **Sensors and actuators are never deleted** by discovery, only flagged `missing`, so zones keep their links.
- `heating_settings` and `heating_status` are single rows, enforced by a check constraint (`id = 1`), seeded by the
  migration. **Heating is seeded off.**
- `boiler_actuator_id` holds an actuator's logical id, not a foreign key: when it is empty, the controller uses the
  one actuator of kind `Boiler`.
- Migrations live in `Persistence/Migrations`. Add one with
  `dotnet ef migrations add <Name> --project Persistence` (from `src/`); `DesignTimeDbContextFactory` supplies a
  context at design time.

## Messaging

```mermaid
flowchart LR
    worker[Worker] -- "reading.{sensorId}<br/>status.{sensorId}" --> ex{{"exchange: sensors<br/>(topic, durable)"}}
    ex -- "reading.#" --> q1[api.sensor-readings]
    ex -- "status.#" --> q2[api.sensor-status]
    q1 --> api1["SensorReadingBroadcaster<br/>caches, then pushes over SignalR"]
    q2 --> api2[SensorStatusChangedLogger]
    api1 -. "fails" .-> r1[api.sensor-readings.retry<br/>TTL 30 s]
    r1 -. "expires" .-> q1
    api1 -. "5th failure" .-> d1[api.sensor-readings.dlq]
    api2 -. "fails" .-> r2[api.sensor-status.retry]
    r2 -. "expires" .-> q2
    api2 -. "5th failure" .-> d2[api.sensor-status.dlq]
```

- **One topic exchange per domain** (`sensors`). The routing key starts with the message type, then the sensor id.
  Sensor ids may contain dots, so bindings use `#`, never `*`.
- **Every consumer owns its queue**, named `{host}.{purpose}`. A new consumer gets every message without affecting
  the others.
- **Messages are JSON**, persistent, with a message id, type and attempt header.
- **Retries go through the broker**: a failed message is republished to `{queue}.retry` with a 30 s expiration and
  returns to the queue when it expires. After 5 attempts it goes to `{queue}.dlq` for a person to look at.
- **Status changes** are worked out in the Worker (`SensorStatusTracker`, in memory): after a restart, the first
  reading of each sensor is the new baseline, not a change.

## Resilience

| Where | What happens on failure | Settings |
|---|---|---|
| Home Assistant REST | Per-attempt timeout, retries with exponential backoff and jitter, total timeout, circuit breaker (opens at 50 % failures over at least 5 calls, for 15 s) | `HomeAssistant:TimeoutSeconds` (10), `MaxRetries` (3) |
| Home Assistant WebSocket | One connection; a broken connection fails the waiting commands with a transient error and is reopened by the next command | `HomeAssistant:TimeoutSeconds` |
| Sensor values | Implausible values replaced by the last good value, then `Unavailable` | `SensorPlausibility:*` |
| RabbitMQ publish (Worker) | Retries (3, from 1 s) and a circuit breaker (30 s) | code defaults in `PublisherReliabilityOptions` |
| RabbitMQ consume (Api) | Retry via `.retry` queue every 30 s, up to 5 attempts, then DLQ; the consumer pauses 30 s after 5 failures in a row | code defaults in `ConsumerReliabilityOptions` |
| Postgres | Npgsql retry on transient failures | `EnableRetryOnFailure()` |
| Background loops | Catch, log, try again on the next tick | the loop intervals |
| Heating controller | A failed run saves nothing and leaves the relay as it is; minimum on/off times and a maximum run time protect the boiler | `heating_settings` |

## Error handling

Every error raised on purpose has a **code** (e.g. `HEAT-0001`) and a message pattern, listed in each project's
`Errors/Error.cs` and thrown through its `Errors/Throw.cs`. The full list is in [errors.md](errors.md); the
mechanism is described in [ErrorReporting](../libs/ErrorReporting/README.md).

```mermaid
flowchart LR
    code[Module code] -- "Throw.X(…)" --> ex{Exception type}
    ex -- NotFoundException --> s404[404]
    ex -- ValidationException --> s400[400]
    ex -- UnauthorizedException --> s401[401]
    ex -- "SensorReadException<br/>NotConfigured" --> s404b[404]
    ex -- "SensorReadException<br/>transient" --> s503[503]
    ex -- "SensorReadException<br/>other" --> s502[502]
    ex -- "other CodedException" --> s500[500]
    s404 & s400 & s401 & s404b & s503 & s502 & s500 --> pd["Problem Details<br/>{ status, title, detail, code }"]
```

- `CodedExceptionHandler` in the Api is the only place that maps exceptions to HTTP. `UnauthorizedException` (a wrong
  password, a locked account) is a **401**. A call refused by a policy is a **403**, answered by the authorization
  middleware without a code.
- A Home Assistant problem is reported as **502 / 503**, never 500: it is an upstream failure, not ours.
- Request validation (`[Range]`, `[Required]` on models) is answered by ASP.NET Core as a 400
  `ValidationProblemDetails` without a code.
- Argument guards (`ArgumentNullException.ThrowIfNull`, …) are bugs in the caller and are not coded.
- In the Worker, `SensorReadException.IsTransient` decides between a quiet log line (try again next tick) and a
  loud error (a configuration problem, such as a bad token).

## Authentication and authorization

Every person signs in: the Api is no longer open to the home network. The module is
[Accounts](../modules/Accounts/README.md); the Api only wires it (`AddAccounts`, `UseAuthentication`,
`UseAuthorization`).

| Part | How |
|---|---|
| Who | **Accounts** in Postgres (ASP.NET Core Identity): an email and password, or a Google, GitHub or Facebook login. A provider is on only when its client id and secret are set. Accounts are never merged by email |
| Session | The cookie `homelab.auth`: HttpOnly, SameSite Lax, 30 days, renewed while in use. Its keys are in `data_protection_keys`, so it survives a restart. The Api answers 401 or 403, never a redirect |
| Roles | `Admin`, `User`, `Guest`. A new account has none (*pending*) and sees nothing until an admin gives it one |
| Rules | Three policies: `Viewer` (any role; also the fallback for an endpoint that names none), `Operator` (User, Admin), `Administrator` (Admin). Each action names its policy or `[AllowAnonymous]` |
| Hub | `SensorsHub` needs `Viewer`. SignalR sends the cookie, so a signed-out browser gets no live readings |
| Freshness | A role change or a deleted account applies within a minute (the security stamp is checked every minute). `GET auth/me` renews the cookie at once if the role changed |
| First admin | `ADMIN_EMAIL` / `ADMIN_PASSWORD` in `.env`: at startup, while no account is Admin, that account gets the role (created if missing). An existing password is never changed |

```mermaid
flowchart LR
    req[Request] --> fh[UseForwardedHeaders]
    fh --> authn["UseAuthentication<br/>cookie homelab.auth"]
    authn --> authz{"UseAuthorization<br/>the endpoint's policy"}
    authz -- "no cookie" --> c401[401]
    authz -- "role not allowed,<br/>or no role" --> c403[403]
    authz -- allowed --> ep[Controller or hub]
```

- **Closed by default.** `Policies.Viewer` is the fallback policy, so a new endpoint that forgets its attribute asks
  for an approved account, not for nothing. `AuthorizationTests` lists every action with its policy, and fails when
  one is missing or different.
- **Behind nginx.** The Api reads `X-Forwarded-Proto` and `X-Forwarded-Host` (`UseForwardedHeaders`), so the redirect
  addresses it gives to Google, GitHub and Facebook are the ones in the browser. The provider callbacks are
  `/api/v1/auth/signin-google`, `-github` and `-facebook`: under `/api/`, so nginx passes them on. See flow 6.
- **Return addresses** after a provider sign-in are limited to the site itself and `Cors:AllowedOrigins`.
- **CORS** sends credentials (`AllowCredentials`), which is why the allowed origins are listed and never `*`.
- **The OpenAPI document** (`/openapi/v1.json`) needs an Admin session. Swagger UI is a static page, so sign in to the
  frontend first; the cookie belongs to the host name and is sent on every port.
- **The Worker has no sign-in.** It serves no requests.

## Observability

| Signal | Path | Where to look |
|---|---|---|
| Logs | Serilog → OTLP → collector → Loki and Seq | Grafana → Explore → Loki, or Seq at `:5341`; events logged inside a request or message carry its trace id |
| Traces | OpenTelemetry → OTLP → collector → Tempo | Grafana → Explore → Tempo |
| Metrics | OpenTelemetry → OTLP → collector → Prometheus | Grafana dashboard **Homelab services**; in Development also `:9464` / `:9465/metrics` |

- Every log goes through source-generated `[LoggerMessage]` methods in one class per project (`HeatingLog`,
  `WorkerLog`, …); CA1848 fails the build otherwise.
- Traces cover incoming HTTP (`Microsoft.AspNetCore`), outgoing HTTP to Home Assistant (`System.Net.Http`), each
  host's own source, and RabbitMQ publish/deliver (`RabbitMQ.Client.*`). Database calls are not traced. A sensor
  message is one trace across both hosts: `{resource.service.name="Worker"} >> {resource.service.name="Api"}`.
- The heating controller saves the reason for every decision (`heating_status.reason`), shown at
  `GET /api/v1/heating/status` and in the frontend's top bar.

## Configuration and secrets

```mermaid
flowchart LR
    env[".env (Docker)<br/>user secrets (IDE)"] --> vars[Environment variables<br/>Section__Key]
    json[appsettings.json<br/>appsettings.Development.json] --> cfg[IConfiguration]
    vars --> cfg
    cfg -- "${HOME_ASSISTANT_API_KEY}<br/>resolved by ConfigurationPlaceholders" --> opts[Options classes<br/>validated at startup]
```

- Each module binds its own section to an options class with data annotations and `ValidateOnStart()`: a bad
  setting stops the host at startup with a clear message instead of failing later.
- Secrets (Home Assistant token, RabbitMQ and Postgres credentials, the first admin's password, the provider
  secrets) never sit in a committed file: `.env` for Docker,
  user secrets for local runs.
- Heating settings are **data**, not configuration: they live in `heating_settings` and change through the Api
  without a restart.

The sections are listed in the [main README](../../README.md#configuration).

## Frontend

React 19, Material UI, React Router, TanStack Query and the SignalR client, built with Vite. Details:
[its README](../../frontend/README.md).

| Page | Route | Uses |
|---|---|---|
| Sign-in | (shown instead of the app) | `auth/me`, `auth/login`, `auth/register`, `auth/providers`; a waiting screen for a pending account |
| Dashboard | `/` (all roles) | `GET sensors`, history, live readings over SignalR |
| Heating | `/heating` (all roles; Guest read-only) | targets, status, zones (hold, boost) |
| Schedule | `/schedule` (User, Admin) | zones, programs, levels, holidays, controller settings |
| Devices | `/devices` (User, Admin) | `GET devices` |
| Actuators | `/actuators` (User, Admin) | actuators: kind, on/off, discovery |
| Users | `/users` (Admin) | accounts: role, delete |

- `src/api/*` holds one module per Api area; `http.ts` turns Problem Details into errors showing `detail`, and sends the
  session cookie.
- `AuthGate` asks `GET auth/me` first and shows the app only to an account with a role. The navigation and the
  buttons follow the role, but only as a courtesy: the Api decides.
- `useLiveSensorReadings` keeps one SignalR connection, writes each pushed reading into the React Query cache, and
  refetches after a reconnect because readings may have been missed.
- In Docker the app calls the Api on its own origin (nginx proxies); with `npm run dev` it calls `VITE_API_URL`.

## Testing

| Kind | Projects | How |
|---|---|---|
| Unit | `ErrorReporting.Tests`, `ConfigurationPlaceholders.Tests`, `Messaging.Sensors.Tests`, `Worker.Tests`, the pure parts of `Heating.Tests` | Plain xUnit, `FakeTimeProvider` for time |
| Adapter | `HomeAssistantBridge.Tests` | Fake `HttpMessageHandler` and fake WebSocket connection: no Home Assistant needed |
| Module + database | `SensorCatalog.Tests`, `Actuators.Tests`, `Heating.Tests` | Real Postgres in Testcontainers, fake Home Assistant behind the abstractions |
| Messaging | `RabbitMqAdapter.Tests`, `RabbitMqAdapter.Reliability.Tests` | Real RabbitMQ in Testcontainers |
| Accounts | `Accounts.Tests` | Real Postgres in Testcontainers and a fake browser that keeps cookies: registering, lockout, roles, the first admin, provider flows |
| Api | `Api.Tests` | `WebApplicationFactory` with fake module services and requests signed in by an `X-Test-Role` header; checks routes, status codes, who may call what (`AuthorizationTests`), Problem Details codes, the SignalR hub, and every error catalog (`ErrorCatalogTests`). `CachedSensorReaderTests` runs the reading cache on a real in-memory `HybridCache` |
| Frontend | `frontend/src/**/*.test.ts(x)` | Vitest + Testing Library |

Run `dotnet test HomelabPlatform.slnx` from `src/` (Docker must be running) and `npm test` in `frontend/`.

## Conventions

- **Build**: `net11.0`, nullable on, StyleCop and the .NET analyzers on, **warnings are errors**. Package versions
  are central in `Directory.Packages.props`.
- **Module shape**: public interfaces and records, `internal` implementations, one `ServiceCollectionExtensions`,
  one `{Project}Log` class, an `Errors` folder if it throws, a `README.md`.
- **Hosts stay thin**: `Program.cs` wires; controllers call one interface and map; mapping is hand-written in
  `Mappers/`.
- **Time** comes from `TimeProvider`, never `DateTime.Now`, so tests control it.
- **Database access** through `IDbContextFactory<HomelabDbContext>`: each operation creates and disposes its own
  context, which suits singletons and background services.
- **Logging** through `[LoggerMessage]` methods; **errors** through `Throw`; both have one class per project.

## Adding things

**A new module**

1. Create `src/modules/<Name>` with a csproj referencing `Persistence` and/or
   `HomeAssistantBridge.Abstractions` as needed, never `HomeAssistantBridge` or another module.
2. Add a public interface, an internal implementation, `ServiceCollectionExtensions.Add<Name>()`, a `<Name>Log`
   class, and `Errors/Error.cs` + `Errors/Throw.cs` with a new code prefix.
3. Register it in the host that needs it; a background service goes in a separate `Add<Name>…()` method used by
   the Worker only.
4. Add entities and configurations in `Persistence`, then a migration.
5. Add `tests/<Name>.Tests`, a `README.md`, and a row in the main README. `ErrorCatalogTests` will check the new
   catalog once the Api references it; add its assembly name to the expected list there.

**A new message**

Add the record and its topic helpers to a `Messaging.<Domain>` library (or to `Messaging.Sensors` if it is about
sensors), publish it from the Worker, and register a consumer with `AddReliableRabbitMqConsumer` and a queue of its
own in the consuming host.

**A new endpoint**

Add the method to the module's interface, a thin controller action with its `[Authorize(Policy = ...)]` (without one the
endpoint needs `Viewer`, and `AuthorizationTests` fails until the action is in its table), request/response models and
mappers in the Api, error codes for any new failure, and an Api test that checks the status and the `code`.

## Known limitations

- **In-memory state per process.** The plausibility memory (`SensorPlausibility`) and the Worker's status tracker
  are lost on restart and not shared between the Api and the Worker. After a restart the first reading is the new
  baseline. The Api's reading cache is the exception: it is kept in Redis.
- **Readings in the Api can be up to 10 minutes old.** Normally a change arrives within a second, but if the
  Worker stops, the last reading is served until it expires. The cache trusts the Worker: a reading it publishes
  is shown as is.
- **One Worker.** The heating controller and the pollers assume a single Worker instance; two would both drive the
  relay.
- **Both hosts migrate the database** at startup. Fine for one Api and one Worker; deploy migrations separately
  before scaling out.
- **Only temperature sensors** are catalogued, and only `switch.*` entities are actuators.
- **Accounts are the platform's own.** There is no password reset and no email check yet: an admin can only delete an
  account, and the person registers again.
- **Google and Facebook need https** (except `localhost`). Until the deployment has an https address, only a password
  and GitHub work on the LAN.
- **One role per account**, and no rights per zone: a User may change every zone.
