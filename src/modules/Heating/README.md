# Heating

The heating: zones, named levels, weekly programs, holidays, and manual holds and boosts, all stored in the database
and changed through the Api; and the **controller** in the Worker that switches the boiler and the zones' valves from
them every minute.

## Model

| Table | Holds |
|---|---|
| `heating_levels` | The four levels and their temperatures: Comfort 21, Eco 18, Night 17, Frost 7 °C |
| `heating_zones` | A zone's name (unique) and **minimum temperature** (default 16 °C): below it, the zone starts the boiler whatever the schedule says |
| `heating_zone_sensors` | The temperature sensors of a zone; the zone's temperature is their average |
| `heating_zone_valves` | The valves (electrovalves, actuators) of a zone: open while it asks for heat. Zones may share a valve |
| `heating_zone_levels` | A zone's own temperature for a level, in place of the shared one (e.g. Bedroom Comfort 20) |
| `heating_switch_points` | The weekly program: days, local time, level, and whether the zone **leads** (decides when the boiler runs) |
| `heating_holidays` | Holidays and away periods: start, end, level, priority, and one zone or every zone |
| `heating_overrides` | A zone's manual hold (a temperature until a time) or boost (heat for N minutes) |
| `heating_settings` | One row: the global switch, the boiler actuator, the time zone, and the controller's settings below |
| `heating_status` | One row: what the controller last decided about the boiler, when it last switched it, and why |
| `heating_zone_status` | Each zone as the controller last saw it: temperature, target, whether it asked for heat, and whether its valves were open |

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
| `staleAfterMinutes` | 240 | A reading older than this is ignored. Thermometers only report when the value changes, up to about 3 h apart in a steady room |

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

## The controller

`HeatingControllerService` runs in the Worker at startup and then every `HeatingController:IntervalSeconds`
(default 60). On each run:

1. **Temperatures.** A zone's temperature is the average of its sensors' readings that are OK, numeric and not
   older than `staleAfterMinutes`. Sensors that discovery flagged missing are skipped. A zone with no usable
   reading asks for nothing. An implausible reading, such as a `0` glitch, never gets here: the sensor's last good
   value stands in for it for a while, then the sensor counts as unavailable (see
   [HomeAssistantBridge](../HomeAssistantBridge/README.md#implausible-readings)).
   In the Worker the readings are the latest ones the Worker published, pushed on every change and polled every
   5 minutes, so a run reads Home Assistant only for zone sensors the Worker does not watch, such as disabled ones (see
   [One heating controller run](../../docs/architecture.md#3-one-heating-controller-run)).
2. **Targets**, as above.
3. **Who asks for heat:**
   - A **leading** zone asks once below target − `turnOnBelow`, and keeps asking until above target +
     `turnOffAbove`. A boost asks until target + `leadCeiling`.
   - **Any** zone asks once below its **minimum**, and keeps asking until above minimum + `guardMargin`. This is
     not acted on while a leading zone is already at target + `leadCeiling` or more, so a cold room does not
     overheat the lead room. While heating is off the minimums don't count; only the frost floor does.
4. **The boiler** is on if any zone asks. A switch is held for at least `minimumOnMinutes` /
   `minimumOffMinutes`, and the boiler stops after `maximumRunMinutes` without a break.
5. **The relay** (the actuator in `boilerActuatorId`, else the only one of kind `Boiler`) is set when it differs
   from the decision. Each switch is logged with its reason, e.g. `On: Office is 15.8 °C, below its minimum
   16.0 °C`. The run is saved in `heating_status` and `heating_zone_status`.
6. **The valves** (`ValveDecision`). A valve is open while **any** zone it belongs to asks for heat (step 3), and
   closed otherwise, so zones that share a valve keep it open for each other. The valves that open are switched
   before the relay, and the ones that close after it, so the boiler is never on against valves just closed. Two
   more rules:
   - While the boiler runs with no zone asking (its minimum on time), the valves open now stay open; if none is,
     all of them open. The boiler never pumps against closed valves. This only applies when every zone has valves:
     a zone without valves is a circuit that is always open.
   - A zone that asks while the boiler waits out its minimum off time already gets its valves open.

   Valves flagged missing by discovery, and the boiler, are never switched as valves. A zone without valves works
   as before: it only starts the boiler.

Who owns the relay and the valves:

- **Heating on:** the controller does. A relay or valve switched by hand is set back on the next run.
- **Heating off:** the controller leaves them alone, unless a zone falls below the frost floor. It then opens that
  zone's valves (closing the others) and turns the boiler on, and turns it off again once that zone is warm.

If Home Assistant can't be read or a relay or valve can't be set, the run is skipped (logged as a warning). What
was not switched yet keeps its state and the next run tries again.

`GET /api/v1/heating/status` shows the last decision, its reason, and each zone as the controller saw it.

In the frontend, the **Heating** page shows the boiler, the zones (with whether their valves are open) and hold /
boost, and the **Schedule** page edits everything above: levels, zones with their sensors and valves, weekly
programs, holidays and the controller's settings. On the **Actuators** page, mark the electrovalves as kind
`Zone valve`; while heating is on, the valves the zones use are locked there like the boiler.

## API

| Endpoint | Does |
|---|---|
| `GET`/`PUT /api/v1/heating/settings` | Reads or replaces the settings (every field is sent). Replacing is for admins |
| `PUT /api/v1/heating/enabled` | Turns heating on or off: `{ "enabled": true }`. The other settings are kept. For users and admins |
| `GET`/`PUT /api/v1/heating/levels` | Reads the levels, or changes the ones sent: `{ "Comfort": 21.5 }` |
| `GET /api/v1/heating/targets` | Every zone's target right now |
| `GET /api/v1/heating/status` | What the controller last decided about the boiler, why, and each zone as it saw it |
| `GET`/`POST /api/v1/heating/zones` | Lists the zones, or adds one: `{ "name": "Office", "sensorIds": ["office-temperature"], "valveIds": ["office-valve"] }` |
| `GET`/`PUT`/`DELETE /api/v1/heating/zones/{id}` | Reads, changes or deletes a zone (its program, override and own holidays go with it) |
| `PUT /api/v1/heating/zones/{id}/program` | Replaces the program: `[{ "days": ["Monday"], "time": "06:30", "level": "Comfort", "lead": true }]` |
| `PUT /api/v1/heating/zones/{id}/hold` | `{ "temperature": 22, "until": "2026-12-09T23:00:00+02:00" }` |
| `PUT /api/v1/heating/zones/{id}/boost` | `{ "minutes": 60 }` |
| `DELETE /api/v1/heating/zones/{id}/override` | Ends the hold or boost |
| `GET`/`POST /api/v1/heating/holidays`, `PUT`/`DELETE …/{id}` | Holidays that have not ended; omit `zoneId` for every zone |

Who may call what: everyone signed in with a role may read; changing levels, zones, programs, holidays, holds, boosts and the on/off switch is for users and admins; replacing the settings is for admins only. See [Accounts](../Accounts/README.md#roles-and-policies).

Temperatures are 5–30 °C. A change that makes no sense, such as a duplicate zone name, an unknown sensor or valve,
the boiler as a zone's valve, two switching points on the same day and time, or a holiday that ends before it
starts, answers 400 with the reason. An unknown zone or holiday answers 404. Each answer carries the error's `code` (`HEAT-0001`…, listed in
`Errors/Error.cs`).

## Export and import

`ISettingsTransfer` copies the configuration from one database to another, e.g. from a laptop to the mini PC. The
Settings panel in the frontend has Export and Import buttons for it.

| Endpoint | Does |
|---|---|
| `GET /api/v1/settings/export` | The whole configuration as JSON (`version` 1) |
| `POST /api/v1/settings/import` | Replaces the configuration with an exported one; answers what changed and any warnings |

The file holds the controller settings, levels, zones (sensors, valves, minimum, own levels, program), every holiday (a
zone's holiday names its zone), each sensor's enabled flag and each actuator's kind. Sensors and actuators are
referred to by logical id, so the links carry over between machines that read the same Home Assistant.

Import is all or nothing, in one transaction:

- Zones and holidays are **replaced**: ones not in the file are deleted, and running holds and boosts end with them.
- The heating's **on/off switch is never imported**: it stays as it is on the target, so an import cannot start
  the boiler on its own.
- Sensors and actuators the target does not have are skipped, with a warning, and so is a zone's link to them
  (a valve that is the boiler on the target too). Files exported before zones had valves import without valves. A
  boiler actuator the target does not have falls back to the actuator of kind Boiler. Sensors and actuators the
  file does not mention are left alone.
- A file that makes no sense (another version, an unknown time zone, two zones with one name, a holiday for a zone
  not in the file, a temperature out of range) answers 400 and changes nothing.

## Registration

Needs `AddPersistence`; the controller also needs `AddHomeAssistantBridge`.

```csharp
builder.Services.AddHeating();              // Api: settings, zones, programs, holidays, targets, status, export/import
builder.Services.AddHeatingController();    // Worker: the above + the controller every interval
```

| Key | Default | Meaning |
|---|---|---|
| `HeatingController:IntervalSeconds` | `60` | Seconds between two controller runs (10–600) |

## Tests

`src/tests/Heating.Tests`: the target and boiler rules as plain unit tests, and the services and the controller
against a PostgreSQL container with a fake Home Assistant (needs Docker).
