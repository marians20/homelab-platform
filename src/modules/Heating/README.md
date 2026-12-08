# Heating

The heating schedule: zones, named levels, weekly programs, holidays, and manual holds and boosts. Every setting is
stored in the database and changed through the Api. This module works out each zone's **target**. Nothing here
switches the boiler yet: the controller that does is the next step.

## Model

| Table | Holds |
|---|---|
| `heating_levels` | The four levels and their temperatures: Comfort 21, Eco 18, Night 17, Frost 7 °C |
| `heating_zones` | A zone's name (unique) and **minimum temperature** (default 16 °C): below it, the zone starts the boiler whatever the schedule says |
| `heating_zone_sensors` | The temperature sensors of a zone; the zone's temperature is their average |
| `heating_zone_levels` | A zone's own temperature for a level, in place of the shared one (e.g. Bedroom Comfort 20) |
| `heating_switch_points` | The weekly program: days, local time, level, and whether the zone **leads** (decides when the boiler runs) |
| `heating_holidays` | Holidays and away periods: start, end, level, priority, and one zone or every zone |
| `heating_overrides` | A zone's manual hold (a temperature until a time) or boost (heat for N minutes) |
| `heating_settings` | One row: the global switch, the boiler actuator, the time zone, and the controller's settings below |

The migration seeds these settings. **Heating starts off**, so a deploy never starts driving the boiler by itself.

| Setting | Default | Meaning |
|---|---|---|
| `enabled` | `false` | Off: every zone is only kept above the frost floor |
| `boilerActuatorId` | `null` | The boiler's actuator; `null` means the one whose kind is `Boiler` |
| `timeZone` | `Europe/Bucharest` | The time zone the programs' times are in |
| `frostFloor` | 5 °C | What every zone is kept above while heating is off |
| `turnOnBelow` / `turnOffAbove` | 0.3 / 0.2 °C | A leading zone asks for heat below target − 0.3 until above target + 0.2 |
| `minimumOnMinutes` / `minimumOffMinutes` | 5 / 5 | The boiler stays on (off) at least this long once switched |
| `guardMargin` | 0.5 °C | A zone under its minimum asks for heat until minimum + 0.5 |
| `leadCeiling` | 1.5 °C | While a cold zone is heated, a leading zone may get up to target + 1.5 |
| `maximumRunMinutes` | 240 | The longest the boiler runs without a break |
| `staleAfterMinutes` | 15 | A sensor reading older than this is ignored |

## How a zone's target is worked out

The first rule that applies wins (`TargetResolver`):

1. **Heating off**: the frost floor.
2. **A hold or boost** that has not ended. A hold aims at its temperature, a boost at the zone's Comfort temperature.
   Both make the zone lead.
3. **A holiday** running now. One for the zone beats one for every zone; then the higher priority, then the later
   start. The zone leads.
4. **The weekly program**: the last switching point at or before now, in the settings' time zone. A point holds
   until the zone's next one, across midnight and across the week, so an evening Night point carries on to the
   morning. The point says whether the zone leads.
5. **Nothing**: the Frost level, without leading.

`GET /api/v1/heating/targets` shows every zone's target, what decided it, whether it leads, and when it next changes.

## API

| Endpoint | Does |
|---|---|
| `GET`/`PUT /api/v1/heating/settings` | Reads or replaces the settings (every field is sent) |
| `GET`/`PUT /api/v1/heating/levels` | Reads the levels, or changes the ones sent: `{ "Comfort": 21.5 }` |
| `GET /api/v1/heating/targets` | Every zone's target right now |
| `GET`/`POST /api/v1/heating/zones` | Lists the zones, or adds one: `{ "name": "Office", "sensorIds": ["office-temperature"] }` |
| `GET`/`PUT`/`DELETE /api/v1/heating/zones/{id}` | Reads, changes or deletes a zone (its program, override and own holidays go with it) |
| `PUT /api/v1/heating/zones/{id}/program` | Replaces the program: `[{ "days": ["Monday"], "time": "06:30", "level": "Comfort", "lead": true }]` |
| `PUT /api/v1/heating/zones/{id}/hold` | `{ "temperature": 22, "until": "2026-12-09T23:00:00+02:00" }` |
| `PUT /api/v1/heating/zones/{id}/boost` | `{ "minutes": 60 }` |
| `DELETE /api/v1/heating/zones/{id}/override` | Ends the hold or boost |
| `GET`/`POST /api/v1/heating/holidays`, `PUT`/`DELETE …/{id}` | Holidays that have not ended; omit `zoneId` for every zone |

Temperatures are 5–30 °C. A change that makes no sense, such as a duplicate zone name, an unknown sensor, two
switching points on the same day and time, or a holiday that ends before it starts, answers 400 with the reason. An
unknown zone or holiday answers 404.

## Registration

Needs `AddPersistence`.

```csharp
builder.Services.AddHeating();
```

## Tests

`src/tests/Heating.Tests`: the target rules as plain unit tests, and the services against a PostgreSQL container
(needs Docker).
