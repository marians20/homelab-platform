# SensorCatalog

Keeps the temperature sensors of Home Assistant in the database, so the platform polls what Home Assistant has
instead of a hand-written list in `appsettings.json`.

## What it does

- **Discovery** (`ISensorCatalog.DiscoverAsync`) lists the devices of Home Assistant (`IDeviceCatalog`) and keeps
  the `sensor.*` entities whose device class is `temperature`. Settings such as
  `number.*_comfort_temperature_min` share the device class and are skipped.
  - A new sensor is added **enabled**.
  - A known sensor gets its name, area and unit refreshed, and `LastSeenAt` set.
  - A sensor no longer found is flagged **missing**, never deleted. The flag clears when it comes back.
  - `Enabled` is never changed by discovery, so a sensor you disabled stays disabled.
- **Listing** (`ListAsync`) returns every sensor with its current reading, through `ISensorReader`. Missing
  sensors carry no reading. In the Api the readings come from its cache of the Worker's readings, so listing
  normally makes no Home Assistant call (see
  [Sensor reading cache](../../docs/architecture.md#sensor-reading-cache)).
- **Polling list** (`GetPolledSensorIdsAsync`) returns the enabled sensors that are not missing. The Worker
  reads it on every poll, so changes apply at the next interval.
- **Entity map**: registers an `ISensorEntityMap` (see HomeAssistantBridge), so `ISensorReader` can read
  catalog sensors by their logical id.

The logical id comes from the entity id: `sensor.kitchen_thermometer_temperature` → `kitchen-thermometer-temperature`.

## Registration

Needs `AddPersistence` (database) and `AddHomeAssistantBridge`.

```csharp
builder.Services.AddHomeAssistantBridge();
builder.Services.AddPersistence(builder.Configuration);

builder.Services.AddSensorCatalog();     // Api: catalog only, discovery on request
builder.Services.AddSensorDiscovery();   // Worker: catalog + discovery at startup and every interval
```

| Key | Default | Meaning |
|---|---|---|
| `SensorDiscovery:IntervalMinutes` | `60` | Minutes between two discovery runs (1–1440). Used by `AddSensorDiscovery`. |

Discovery that fails (Home Assistant or the database unreachable) is logged and retried at the next interval.

## API

| Endpoint | Does |
|---|---|
| `GET /api/v1/sensors` | Lists the sensors with their current values |
| `GET /api/v1/sensors/{id}/history?hours=24` | The sensor's values over the last 1–168 hours, oldest first (`value` is `null` while unavailable). Unknown id: 404 |
| `POST /api/v1/sensors/discover` | Runs discovery now; returns `{ added, updated, missing, total }` |

## Database

The table `temperature_sensors` lives in the `Persistence` project (`src/Persistence`), with the `DbContext`,
the entity configurations and the migrations. Pending migrations are applied when the Api or the Worker starts.

To change the schema, edit the entity and its configuration, then add a migration from `src`:

```shell
dotnet tool restore
dotnet ef migrations add <Name> --project Persistence
```

## Tests

`src/tests/SensorCatalog.Tests` runs against a PostgreSQL container, so it needs Docker.
