# Actuators

The execution elements: Home Assistant switches (`switch.*`) kept in the database, which the platform can turn on and
off. The boiler relay (`switch.centrala`) has the kind `Boiler`; the zones' electrovalves have the kind `Valve`.

## What it does

- **Discovery** (`IActuatorCatalog.DiscoverAsync`) lists the devices of Home Assistant and keeps every `switch.*`
  entity: relays, plugs, and also controls such as a plug's child lock or the Zigbee bridge's permit-join.
  - A new switch is added with **no kind**.
  - A known one gets its name and area refreshed, and `LastSeenAt` set.
  - A switch no longer found is flagged **missing**, never deleted. Its kind is kept, and the flag clears when it comes back.
- **Kind** (`SetKindAsync`) says what a switch drives: `Boiler` or `Valve` (a heating zone's electrovalve); clear it
  with `null`. `Valve` is a label for people and for sorting: a zone can use any switch but the boiler as a valve.
- **Listing** (`ListAsync`) returns every actuator with its current state (`On`, `Off`, `Unavailable`, `Unknown`),
  read from Home Assistant in one call.
- **Switching** (`SwitchAsync`) turns an actuator on or off through Home Assistant's `switch.turn_on` /
  `switch.turn_off`, and returns the state Home Assistant reports right after. Every switch is logged at
  Information level with the actuator, its entity id, kind and the requested state.

The logical id comes from the entity id: `switch.centrala` → `centrala`.

## Registration

Needs `AddPersistence` (database) and `AddHomeAssistantBridge` (`ISwitchController`, `IDeviceCatalog`).

```csharp
builder.Services.AddActuators();            // Api: list, kind, switching, discovery on request
builder.Services.AddActuatorDiscovery();    // Worker: the above + discovery at startup and every interval
```

| Key | Default | Meaning |
|---|---|---|
| `ActuatorDiscovery:IntervalMinutes` | `60` | Minutes between two discovery runs (1–1440). Used by `AddActuatorDiscovery`. |

## API

| Endpoint | Does |
|---|---|
| `GET /api/v1/actuators` | Lists the actuators with their current states |
| `POST /api/v1/actuators/discover` | Runs discovery now; returns `{ added, updated, missing, total }` |
| `PUT /api/v1/actuators/{id}/kind` | `{ "kind": "Boiler" }` or `{ "kind": null }`. Unknown kind: 400 |
| `PUT /api/v1/actuators/{id}/state` | `{ "on": true }` turns it on, `false` off. Returns the actuator with its new state |

An unknown actuator id answers 404 with code `ACT-0001`. Home Assistant failures answer 503 (retry may help) or 502.

## Database

The `actuators` table (`src/Persistence`): logical id and entity id, both unique; name, area, `kind` (stored by
name), `missing`, first and last seen.

## Tests

`src/tests/Actuators.Tests` runs against a PostgreSQL container, so it needs Docker.
