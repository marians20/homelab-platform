# HomeAssistantBridge

Reads sensors from [Home Assistant](https://www.home-assistant.io/) through its REST API, watches them for changes
and lists its devices through its WebSocket API. It is a secondary (driven) adapter: the application depends only
on the `ISensorReader`, `ISensorReadingStream` and `IDeviceCatalog` ports and never sees HTTP, WebSockets or Home
Assistant types.

```
Core / Worker / Api ──► ISensorReader      ISensorReadingStream      IDeviceCatalog     (HomeAssistantBridge.Abstractions)
                              ▲                    ▲                     ▲
                              │ implements         │ implements          │ implements
                HomeAssistantSensorReader  HomeAssistantSensorStream  HomeAssistantDeviceCatalog   (HomeAssistantBridge)
                              │                    └──────────┬──────────┘
                     HomeAssistantClient           HomeAssistantWebSocketClient
                              │ HTTPS                  │ WSS
                              ▼                        ▼
                  Home Assistant /api/...    Home Assistant /api/websocket
```

| Project | Contains | Who references it |
|---|---|---|
| `HomeAssistantBridge.Abstractions` | `ISensorReader`, `ISensorReadingStream`, `IDeviceCatalog`, `SensorId`, `SensorReading`, `HistoryPoint`, `SensorStatus`, `Device`, `DeviceEntity`, `SensorReadException` | Any code that reads sensors or lists devices |
| `HomeAssistantBridge` | The adapter, its configuration, DI registration and health check | Only the composition root (`Program.cs`) |
| `tests/HomeAssistantBridge.Tests` | Unit tests (no network needed) | — |

## Quick start

### 1. Create an access token in Home Assistant

1. Preferably create a dedicated **non-admin** user for this service (Settings → People → Add person,
   allow login). A leaked token then can't change your HA configuration.
2. Log in as that user, open the profile (bottom left) → **Security** → **Long-lived access tokens** →
   **Create token**. Copy it; it is shown only once.

> Home Assistant may ban an IP address after repeated failed logins (`ip_ban_enabled` in `http:`).
> If the token is wrong, stop the service after the first failed health check instead of letting it poll.

### 2. Reference the projects

```shell
dotnet add <YourHost>.csproj reference modules/HomeAssistantBridge/HomeAssistantBridge.csproj
```

Projects that only *use* sensors should reference `HomeAssistantBridge.Abstractions` instead.

### 3. Configure

`appsettings.json`:

```json
{
  "HomeAssistant": {
    "BaseUrl": "https://manunu.go.ro",
    "Token": "${HOME_ASSISTANT_API_KEY}",
    "TimeoutSeconds": 10,
    "MaxRetries": 3,
    "Sensors": {
      "living-room.temperature": "sensor.living_room_temperature",
      "living-room.humidity": "sensor.living_room_humidity",
      "front-door": "binary_sensor.front_door"
    }
  }
}
```

Never put the real token in `appsettings.json`. `${HOME_ASSISTANT_API_KEY}` is a placeholder, replaced at
startup with that environment variable by the ConfigurationPlaceholders library
(`builder.Configuration.AddEnvironmentPlaceholders()`, see [its README](../../libs/ConfigurationPlaceholders/README.md)):

```shell
export HOME_ASSISTANT_API_KEY="<token>"
```

If the variable is not set, the token is empty and startup fails with "The Token field is required".
User secrets (`dotnet user-secrets --project Worker set "HomeAssistant:Token" "<token>"`) still work and
take precedence over the placeholder.

### 4. Register

```csharp
using HomeAssistantBridge;

builder.Services.AddHomeAssistantBridge();                       // ISensorReader, IDeviceCatalog
builder.Services.AddHealthChecks().AddHomeAssistant();          // optional
```

`AddHomeAssistantBridge(sectionName)` accepts a different section name if needed.

## Configuration reference

| Key | Required | Default | Meaning |
|---|---|---|---|
| `BaseUrl` | yes | — | Absolute `http`/`https` URL of Home Assistant. A sub-path (`https://host/ha`) is supported. |
| `Token` | yes | — | Long-lived access token. Keep it in user secrets / environment variables. |
| `TimeoutSeconds` | no | `10` | Timeout of **one** HTTP attempt (1–120). |
| `MaxRetries` | no | `3` | Retries for transient failures (1–10). |
| `Sensors` | no | empty | Map of **logical sensor id → Home Assistant entity id**. Logical ids are case-insensitive. |

The configuration is validated when the host starts. A missing token, a non-http(s) URL or a sensor
value that is not an entity id (`domain.object_id`) stops the application with an
`OptionsValidationException` naming the field.

The `Sensors` map is read on every call, so edits to `appsettings.json` apply without a restart.
`BaseUrl`, `Token` and the timeouts are read once at startup.

### Other sources of mappings (`ISensorEntityMap`)

An id that `Sensors` does not map is looked up in every registered `ISensorEntityMap`, in registration order,
with one batched call per map. Configuration always wins. The SensorCatalog module registers one backed by the
database, so the reader can read every sensor discovery found without touching `appsettings.json`. With no map
registered, only `Sensors` is used.

### Why logical sensor ids?

The application asks for `living-room.temperature`, not `sensor.living_room_temperature`. If you replace
a device or rename an entity in Home Assistant, only the `Sensors` map changes. To find entity ids,
open Home Assistant → Settings → Devices & services → **Entities**, or Developer tools → **States**.

## Using `ISensorReader`

Inject `ISensorReader` wherever sensors are needed:

```csharp
using HomeAssistantBridge.Abstractions;

public sealed class ClimateService(ISensorReader sensors)
{
    public async Task<double?> GetLivingRoomTemperatureAsync(CancellationToken ct)
    {
        var reading = await sensors.GetAsync("living-room.temperature", ct);

        return reading.Status == SensorStatus.Ok ? reading.NumericValue : null;
    }
}
```

`SensorId` converts implicitly from `string`, so `"living-room.temperature"` can be passed directly.

### Current value of one sensor

```csharp
SensorReading r = await sensors.GetAsync("living-room.temperature", ct);
// r.RawValue     "21.4"        value exactly as HA reports it (null if not Ok)
// r.NumericValue 21.4          parsed number, null for non-numeric states like "on"
// r.Unit         "°C"          from the unit_of_measurement attribute
// r.Status       Ok | Unavailable | Unknown
// r.LastChanged  when the value last changed
// r.LastUpdated  when HA last refreshed the sensor
```

Home Assistant returns states as strings. Numbers are parsed with `.` as the decimal separator,
whatever the machine's regional settings. Non-numeric states (`"on"`, `"home"`, `"heat"`) keep their
`RawValue` and have `NumericValue == null`. `"unavailable"` and `"unknown"` are **not** errors: they
come back as a reading with `Status` set and no value.

### Several sensors at once

```csharp
IReadOnlyList<SensorReading> readings = await sensors.GetManyAsync(
    ["living-room.temperature", "living-room.humidity", "front-door"], ct);
```

- Results are in the order requested; a sensor listed twice is fetched once.
- Fewer than 16 distinct sensors: one request per sensor, in parallel. 16 or more: a single
  `GET /api/states` returning every entity, filtered locally. One state is about 0.5 KB; the full list is every
  entity in Home Assistant (about 100 KB for 200 entities), so a few sensors are far cheaper one by one.
- If any sensor is unmapped or missing in Home Assistant, the **whole call fails** (no partial results).

### History

```csharp
var to = DateTimeOffset.UtcNow;
IReadOnlyList<HistoryPoint> points = await sensors.GetHistoryAsync(
    "living-room.temperature", to.AddHours(-24), to, ct);

foreach (var p in points)
{
    Console.WriteLine($"{p.Timestamp:u} {p.RawValue} ({p.Status})");
}
```

- One point per state change, oldest first.
- The first point is the value that was current at `from`, so its timestamp can be earlier than `from`.
- An empty list means "no changes in that range"; an unknown entity throws `NotFound`.
- Home Assistant keeps history only for its recorder's `purge_keep_days` (10 days by default).
- Long ranges can be slow; raise `TimeoutSeconds` if multi-week queries time out.
- History is returned as Home Assistant recorded it, glitches included (see below).

## Implausible readings

Thermometers sometimes report a glitch, typically `0`, for one report. `ISensorReader` (`PlausibleSensorReader`
around `HomeAssistantSensorReader`) catches these in `GetAsync` and `GetManyAsync`, so every consumer gets the
cleaned value.

1. **Reference.** Each sensor's last good value, kept in memory for `ReferenceHours`. A sensor without one (first
   read since the process started, or not read for that long) gets the median of its history over that period.
2. **Suspect.** A reading more than `MaxJump` away from the reference.
3. **Re-read.** A new suspect report is re-read once: Home Assistant is asked to refresh the sensor
   (`homeassistant.update_entity`), and after `ReReadDelaySeconds` the suspect sensors are read again. Integrations
   that poll their device read it again; ones the device pushes to keep the glitch until the device's next report,
   so the same report is never re-read twice.
4. **Real change or glitch.** A suspect value is taken once Home Assistant has a *different* report (new
   `last_updated`) within `MaxJump` of it: a real change, such as an opened window, is reported again; a stuck glitch
   is not.
5. **In its place**, the last good value, marked `Estimated`, for up to `HoldMinutes` after it was seen; after that
   the reading is `Unavailable`. Each anomaly is logged once as a warning.

| Key | Default | Meaning |
|---|---|---|
| `SensorPlausibility:Enabled` | `true` | Off: readings are passed on as Home Assistant reports them |
| `SensorPlausibility:MaxJump` | `5` | How far (in the sensor's unit) a reading may be from the reference |
| `SensorPlausibility:ReferenceHours` | `6` | How long the last good value is the reference; also the history window |
| `SensorPlausibility:HoldMinutes` | `30` | How long the last good value stands in for a suspect reading |
| `SensorPlausibility:ReReadDelaySeconds` | `5` | Wait between the refresh and the re-read |

The memory is per process: the Worker and the Api each keep their own.

## Error handling

Every failure surfaces as `SensorReadException`. Its `Code` says which error it is (`HA-0001`…, listed in
`Errors/Error.cs`), its `Failure` property says what kind, and `SensorId` says which sensor (when applicable):

| `Failure` | Cause | What to do |
|---|---|---|
| `NotConfigured` | Logical id not in `HomeAssistant:Sensors` nor in any `ISensorEntityMap`. No request is sent. | Fix configuration, or run discovery. |
| `NotFound` | Mapped entity does not exist in Home Assistant. | Fix the entity id. |
| `Unauthorized` | 401/403: token missing, wrong or revoked. | Fix the token. Not retried. |
| `Transient` | Network error, timeout, 5xx, 408, 429, or requests paused after repeated failures. | Try again later. `ex.IsTransient` is `true`. |
| `InvalidResponse` | Unexpected status or body Home Assistant should not send. | Check HA version / proxy in between. |

```csharp
try
{
    var reading = await sensors.GetAsync("boiler.power", ct);
}
catch (SensorReadException ex) when (ex.IsTransient)
{
    logger.HomeAssistantUnreachable(ex.Message);              // [LoggerMessage] methods, see the main README
}
catch (SensorReadException ex)
{
    logger.SensorMisconfigured(ex, ex.SensorId, ex.Failure);
}
```

Cancelling the `CancellationToken` throws the usual `OperationCanceledException`, not
`SensorReadException`. Passing `from >= to` to `GetHistoryAsync` throws `ArgumentException`.

## Switching (`ISwitchController`)

`ISwitchController` reads and sets `switch.*` entities (relays, plugs):

```csharp
var states = await switches.GetStatesAsync(["switch.centrala"], ct);   // GET /api/states/switch.centrala
var now = await switches.SetAsync("switch.centrala", on: true, ct);    // POST /api/services/switch/turn_on
```

`SetAsync` checks the entity exists first (Home Assistant accepts a service call for an unknown entity and does
nothing), then returns the state Home Assistant reports right after the call; a slow device may still report its
old state. An entity that is not `switch.*` throws `ArgumentException`. Failures are `SensorReadException`, as for
reads. The Actuators module uses it.

## Listing devices (`IDeviceCatalog`)

Home Assistant's REST API only knows entities. Devices (a thermostat exposing temperature, humidity
and battery entities) are only available through its WebSocket API, which `IDeviceCatalog` uses.
The SensorCatalog module uses it to discover temperature sensors. Use it yourself to find entity ids to put in
`HomeAssistant:Sensors`:

```csharp
public sealed class DeviceReport(IDeviceCatalog catalog)
{
    public async Task PrintAsync(CancellationToken ct)
    {
        foreach (var device in await catalog.ListDevicesAsync(ct))
        {
            Console.WriteLine($"{device.Name} ({device.Manufacturer} {device.Model}) in {device.Area ?? "no area"}");

            foreach (var e in device.Entities.Where(e => e.Domain == "sensor"))
            {
                Console.WriteLine($"    {e.EntityId} = {e.State} {e.Unit} [{e.DeviceClass}]");
            }
        }
    }
}
```

```
Living room thermostat (Acme T-1000) in Living room
    sensor.thermostat_humidity = 48 % [humidity]
    sensor.thermostat_temperature = 21.4 °C [temperature]
```

- `Device`: `Id`, `Name` (your override if set), `Manufacturer`, `Model`, `Area` (room name), `Entities`.
- `DeviceEntity`: `EntityId`, `Name`, `Domain` (`sensor`, `binary_sensor`, `switch`, …), `DeviceClass`
  (`temperature`, `door`, …), `Unit`, current `State`.
- Disabled devices and disabled entities are left out. Entities without a device (helpers, templates)
  are not listed.
- Devices are ordered by area, then name; devices without an area come last.
- Unlike `ISensorReader`, results contain Home Assistant's own ids. That is the point of discovery;
  keep the rest of the application on logical sensor ids.

> The device, entity and area registry commands may require an **admin** user's token, depending on
> your Home Assistant version. A non-admin token then fails with `Unauthorized` and a hint saying so.

### How the WebSocket client works

`HomeAssistantWebSocketClient` (internal) opens one connection to `wss://<host>/api/websocket`
(`ws://` for an `http` base URL) on first use and shares it between all callers:

1. Home Assistant sends `auth_required`; the client answers with the token; `auth_ok` or
   `auth_invalid` (→ `Unauthorized`) follows.
2. Each command gets a unique, increasing `id`. Several commands can run at once; a background loop
   routes each `result` back to its caller. `ListDevicesAsync` sends its four commands
   (`config/device_registry/list`, `config/entity_registry/list`, `config/area_registry/list`,
   `get_states`) in parallel over the same connection.
3. Each command, including connecting when needed, is limited to `TimeoutSeconds` (→ `Transient`).
4. If the connection drops, waiting commands fail as `Transient` and the next command reconnects.
   There is no automatic retry over WebSocket; call again.
5. The connection is closed when the DI container is disposed (application shutdown).
6. A ping every 30 s must be answered within 30 s, or the connection counts as dropped, so a dead connection is noticed
   even when nothing else is sent.

### Watching sensors

`ISensorReadingStream.WatchAsync(ids)` subscribes over the same connection with `subscribe_entities`, limited to the
sensors' entity ids, so Home Assistant sends nothing about its other entities:

1. Home Assistant first sends the current state of every entity (`a`), then only what changes (`c`, with the changed
   fields under `+` and removed attributes under `-`), with times in Unix seconds. `EntityStates` keeps each entity's
   full state and applies the changes to it.
2. Each new or changed state becomes a `SensorReading`, checked for plausibility exactly like `ISensorReader`'s.
3. Stopping the enumeration sends `unsubscribe_events`. A dropped connection ends it with a transient
   `SensorReadException`: call `WatchAsync` again.

A state change that touches only attributes (a renamed sensor, say) produces a reading too, with the same value.

Error results map to `SensorReadFailure` by Home Assistant's error code: `unauthorized`/`not_allowed`
→ `Unauthorized`, `not_found` → `NotFound`, `timeout`/`unknown_error`/`home_assistant_error` →
`Transient`, anything else (e.g. `unknown_command`) → `InvalidResponse`.

## Retries and timeouts

Each REST request goes through the standard .NET resilience pipeline, tuned for one home server
(WebSocket commands only have the per-command timeout described above):

- **Per-attempt timeout:** `TimeoutSeconds`.
- **Retries:** up to `MaxRetries`, with exponential backoff (about 1 s, 2 s, 4 s, plus jitter), for
  network errors, timeouts, 5xx, 408 and 429 (honouring `Retry-After`). 401/403 and 404 are not retried.
- **Total timeout:** all attempts plus backoff; computed from the two settings above.
- **Circuit breaker:** when at least half of 5 or more recent attempts fail, requests are paused for
  15 seconds and fail immediately as `Transient`, so an offline Home Assistant isn't hammered.

The settings live in `ServiceCollectionExtensions.ConfigureResilience`.

## Health check

```csharp
builder.Services.AddHealthChecks().AddHomeAssistant(
    name: "home-assistant",
    failureStatus: HealthStatus.Unhealthy,
    tags: ["external"],
    timeout: TimeSpan.FromSeconds(30));

app.MapHealthChecks("/health");   // in a web host
```

It calls `GET /api/`. On failure, the result's `Data["failure"]` holds the `SensorReadFailure` name
(e.g. `Unauthorized`). Calls go through the retry pipeline, so give the check a timeout that allows for
retries.

## Example: Worker polling

`Worker` polls the enabled sensors of the sensor catalog (`src/modules/SensorCatalog`), which reads them through
this module, and logs one line per sensor per interval:

```
Health check home-assistant: Healthy - Home Assistant API is reachable.
Sensor kitchen-thermometer-temperature = 15 °C (Ok, changed 2026-12-07 22:57:25Z)
```

Transient failures are logged as warnings and retried at the next interval. Configuration
problems (bad token, unknown sensor) are logged as errors.

To see every device and its entities, set `"ListDevicesOnStartup": true` under `SensorPolling`. The Worker then
logs them once at startup (see [Listing devices](#listing-devices-idevicecatalog)).

To check a token by hand:

```shell
curl -H "Authorization: Bearer $TOKEN" https://manunu.go.ro/api/
# {"message":"API running."}
curl -H "Authorization: Bearer $TOKEN" https://manunu.go.ro/api/states/sensor.living_room_temperature
```

## Testing

```shell
dotnet test tests/HomeAssistantBridge.Tests
```

The tests use a fake HTTP handler and an in-memory fake of the WebSocket API, and never touch the network. The sample Home Assistant
responses are written from the documented API format; replace them with responses captured from your
instance (look for `TODO` in the test files) to pin the real format.

## Home Assistant endpoints used

| Call | Endpoint |
|---|---|
| Health check | `GET /api/` |
| `GetAsync`, `GetManyAsync` and `ISwitchController.GetStatesAsync` (< 16 entities) | `GET /api/states/{entity_id}` |
| `GetManyAsync` and `ISwitchController.GetStatesAsync` (≥ 16 entities) | `GET /api/states` |
| `GetHistoryAsync`, a sensor's first plausibility reference | `GET /api/history/period/{from}?filter_entity_id=…&end_time=…&minimal_response&no_attributes` |
| Re-reading a suspect sensor | `POST /api/services/homeassistant/update_entity` |
| `ISwitchController.SetAsync` | `POST /api/services/switch/turn_on` / `turn_off` |
| `ListDevicesAsync` | WebSocket `/api/websocket`: `config/device_registry/list`, `config/entity_registry/list`, `config/area_registry/list`, `get_states` |
| `ISensorReadingStream.WatchAsync` | WebSocket `/api/websocket`: `subscribe_entities` with the sensors' `entity_ids`, `unsubscribe_events` when the caller stops |

REST requests send `Authorization: Bearer <Token>`; the WebSocket connection sends the same token in
its `auth` message. Besides reading, the adapter switches switches and asks Home Assistant to refresh a suspect
sensor.

## Limitations and possible extensions

- **A watch ends with its connection.** `WatchAsync` throws a transient `SensorReadException` when the WebSocket
  drops, and the caller watches again; changes in between are not replayed. The Worker's slow poll covers that gap.
- **No caching here.** The bridge always asks Home Assistant. The Api puts its own cache in front of
  `ISensorReader` (`CachedSensorReader`, fed by the Worker's readings); see
  [Sensor reading cache](../../docs/architecture.md#sensor-reading-cache).
- **One entity per history call.** History for several sensors at once would need a bulk variant.
