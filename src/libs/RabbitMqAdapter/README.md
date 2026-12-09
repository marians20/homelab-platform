# RabbitMqAdapter

Publishes and consumes JSON messages through RabbitMQ, on top of the official
[RabbitMQ.Client](https://www.rabbitmq.com/client-libraries/dotnet) (v7). It is the generic transport: it knows
nothing about sensors or devices.

Each use case gets its own small library on top of this one (a "satellite", e.g. `Messaging.Sensors`) that holds
its message records, its exchange, queue and routing-key names, and one registration helper. A satellite holds
contracts and wiring only: no connections, no retry logic, no business logic.

## Setup

```json
{
  "RabbitMq": {
    "Host": "localhost",
    "Port": 5672,
    "UserName": "admin",
    "Password": "${RABBITMQ_PASSWORD}"
  }
}
```

```csharp
using RabbitMqAdapter;

builder.Services.AddRabbitMq();
```

| Setting | Default | Meaning |
|---|---|---|
| `Host` | (required) | Broker host: `localhost`, or `rabbitmq` inside Docker Compose |
| `Port` | `5672` | AMQP port |
| `VirtualHost` | `/` | Virtual host |
| `UserName` / `Password` | `guest` / `guest` | RabbitMQ only lets `guest` in from localhost |
| `ConnectRetrySeconds` | `5` | Wait between attempts while a consumer cannot reach the broker at startup |

The configuration is validated at startup. The connection opens on first use; after that the client reconnects
by itself and restores its channels and consumers.

## Publish

```csharp
public sealed class SensorPoller(IMessagePublisher publisher)
{
    public Task ReportAsync(SensorReading reading, CancellationToken ct) =>
        publisher.PublishAsync("sensors", $"sensor.{reading.SensorId}", reading, ct);
}
```

`PublishAsync` declares the exchange (durable, topic) on first use, sends the message as persistent JSON, and
returns once the broker has confirmed it. If the broker is unreachable or refuses the message, it throws.

## Consume

```csharp
public sealed class SensorReadingHandler(ILogger<SensorReadingHandler> logger) : IMessageHandler<SensorReading>
{
    public Task HandleAsync(SensorReading message, MessageContext context, CancellationToken ct)
    {
        logger.SensorReadingReceived(message.SensorId, message.Value);
        return Task.CompletedTask;
    }
}

// In the project's log class (see "Logging" in the main README)
[LoggerMessage(LogLevel.Information, "{Sensor} = {Value}")]
public static partial void SensorReadingReceived(this ILogger logger, string sensor, double value);

builder.Services.AddRabbitMqConsumer<SensorReading, SensorReadingHandler>(
    new MessageSubscription(Exchange: "sensors", Queue: "api.sensor-readings", RoutingKey: "sensor.#"));
```

The consumer runs in the background for the life of the app. It declares the exchange, the queue, the binding
and the queue's dead-letter queue. The handler is resolved in its own DI scope for every message.

| The handler... | The message is... |
|---|---|
| returns | acknowledged and removed |
| throws | moved to `{queue}.dlq` |
| cannot read the message (invalid JSON, `null`) | moved to `{queue}.dlq`, the handler is not called |
| is interrupted by shutdown | put back on the queue for the next consumer |

There are no automatic retries: a message that fails goes straight to the DLQ, so one bad message cannot block
the queue. Inspect or move dead-lettered messages in the RabbitMQ management UI. For retries and a circuit breaker,
register the consumer with [RabbitMqAdapter.Reliability](../RabbitMqAdapter.Reliability/README.md) instead.

What happens to a failed message is decided by the consumer's `IDeliveryStrategy`. The default is the table above;
`AddRabbitMqConsumer(subscription, strategyFactory)` takes another.

## Wire format and topology

- **Body**: JSON, camelCase (`JsonSerializerDefaults.Web`). Content type `application/json`.
- **Properties**: `message_id` (a new GUID), `type` (the .NET type's full name), `timestamp`, persistent delivery.
- **Headers** (optional): `x-attempt` and `x-original-routing-key`, set when a retry policy republishes a message.
  The handler sees them as `MessageContext.Attempt` and `MessageContext.RoutingKey`.
- **Exchanges**: durable topic exchanges, named by the caller.
- **Queues**: durable, one per consumer, each with its own `{queue}.dlq` queue reached through the default
  exchange.

Things to know:

- **A message published before its queue exists is dropped.** A topic exchange routes only to queues bound at
  that moment. The queue is created the first time its consumer starts, and stays after that (it is durable).
- **Queue settings are fixed once declared.** RabbitMQ refuses to redeclare a queue with different arguments
  (`PRECONDITION_FAILED`). To change one, delete the queue in the management UI and restart the consumer.
- **Two apps on the same queue share its messages.** For each app to receive every message, give each its own
  queue bound to the same exchange.
- **Messages only grow.** Add fields; never rename or remove them. Publisher and consumer are deployed
  separately, so a breaking change needs a new message type.

## Tracing

RabbitMQ.Client creates the spans itself and carries the trace context in the message headers, so a trace runs
from the publisher, through the broker, into the handler. Listen to its activity sources:

```csharp
builder.Services.ConfigureOpenTelemetryTracerProvider(t => t.AddSource("RabbitMQ.Client.*"));
```

## Tests

`tests/RabbitMqAdapter.Tests` has unit tests and integration tests against a real broker started by
[Testcontainers](https://dotnet.testcontainers.org/). The integration tests need Docker.
