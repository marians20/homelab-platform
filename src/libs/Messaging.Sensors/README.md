# Messaging.Sensors

The sensor messages services exchange through RabbitMQ: the message records, where they travel, and helpers to
publish them. A satellite of [RabbitMqAdapter](../RabbitMqAdapter/README.md): contracts and wiring only, no
connections, retries or business logic.

## Messages

| Message | Published when | Routing key |
|---|---|---|
| `SensorReadingMessage` | every time a sensor is polled | `reading.{sensorId}` |
| `SensorStatusChangedMessage` | a sensor's status differs from its previous reading (`Ok` / `Unavailable` / `Unknown`) | `status.{sensorId}` |

Both go to the `sensors` topic exchange. The message type comes first in the routing key because sensor ids may
contain dots (`living-room.temperature`): a binding selects a type with `reading.#` or `status.#`.

A reading with `estimated: true` replaces an implausible value the sensor reported (see
[HomeAssistantBridge](../../modules/HomeAssistantBridge/README.md#implausible-readings)): its value is the sensor's
last good one.

On the wire the messages are camelCase JSON and the status is a string (`"Unavailable"`), so adding a status never
shifts existing ones. Add fields only; never rename or remove them.

## Publish

```csharp
await publisher.PublishSensorReadingAsync(new SensorReadingMessage(...), ct);
await publisher.PublishSensorStatusChangedAsync(new SensorStatusChangedMessage(...), ct);
```

## Consume

The app decides how reliable its consumer is; `SensorTopics` gives the subscription. Each consumer needs its own
queue, and a queue carries one message type.

```csharp
// With retries and a circuit breaker (RabbitMqAdapter.Reliability):
builder.Services.AddReliableRabbitMqConsumer<SensorReadingMessage, SensorReadingBroadcaster>(
    SensorTopics.Readings("api.sensor-readings"));

// Or plain (failures go straight to the DLQ), and only one sensor:
builder.Services.AddRabbitMqConsumer<SensorStatusChangedMessage, FrontDoorAlarm>(
    SensorTopics.StatusChanges("alarm.front-door", sensorId: "front-door"));
```

## Who uses it

- **Worker** publishes a reading per poll, and a status change when a sensor's status differs from the last one it
  published. After a restart, the first reading of each sensor is the new baseline, not a change.
- **Api** consumes both and logs them (queues `api.sensor-readings` and `api.sensor-status`, with retries).
