# RabbitMqAdapter.Reliability

Retries and circuit breakers for [RabbitMqAdapter](../RabbitMqAdapter/README.md). Opt in per consumer, and once
for the publisher.

```csharp
using RabbitMqAdapter;
using RabbitMqAdapter.Reliability;

builder.Services.AddRabbitMq();
builder.Services.AddRabbitMqPublisherReliability();

builder.Services.AddReliableRabbitMqConsumer<SensorReading, SensorReadingHandler>(
    new MessageSubscription("sensors", "api.sensor-readings", "sensor.#"),
    o =>
    {
        o.MaxAttempts = 5;
        o.RetryDelay = TimeSpan.FromSeconds(30);
    });
```

Consumers registered with plain `AddRabbitMqConsumer` keep the core behaviour: a failed message goes straight to
the DLQ.

## Consumers

### Retries through the broker

When the handler throws, the message is republished to `{queue}.retry` with an expiration of `RetryDelay`.
When it expires, RabbitMQ moves it back to the consumer's own queue (not the exchange, so no other consumer
sees it again) and the handler gets it as the next attempt. After `MaxAttempts` it goes to `{queue}.dlq`.

```
publish ──► exchange ──► queue ──► handler ──fails──► {queue}.retry ──(RetryDelay)──┐
                           ▲                    │                                    │
                           └────────────────────┼────────────────────────────────────┘
                                                └── last attempt failed ──► {queue}.dlq
```

- Retries survive restarts: the waiting message is in RabbitMQ, not in memory.
- The consumer never waits for a retry: it carries on with the next message.
- The handler sees `context.Attempt` (1, 2, …) and the original `context.RoutingKey`, carried in the
  `x-attempt` and `x-original-routing-key` headers.
- A message that cannot be read (invalid JSON) is not retried: it goes straight to the DLQ.
- The copy is confirmed by the broker before the original is acknowledged, so a crash in between means a
  duplicate delivery, never a lost message. Make handlers idempotent.

### Circuit breaker: pause, don't burn retries

After `BreakerFailureThreshold` failures in a row (e.g. the database is down), the circuit opens and the consumer
pauses for `BreakDuration`. It holds the current message and takes no new ones, so the rest wait safely in RabbitMQ
instead of using up their attempts. When the break ends, the next message is the trial: a success closes the
circuit, a failure opens it again.

| Option | Default | Meaning |
|---|---|---|
| `MaxAttempts` | `5` | Deliveries to the handler, the first included. `1` = no retries |
| `RetryDelay` | `30 s` | Wait in `{queue}.retry` before the next attempt |
| `BreakerFailureThreshold` | `5` | Failures in a row that open the circuit. `0` = no circuit breaker |
| `BreakDuration` | `30 s` | How long the consumer pauses |

Options are validated when the consumer is registered.

## Publisher

`AddRabbitMqPublisherReliability` wraps `IMessagePublisher` in a [Polly](https://www.pollydocs.org/) pipeline. Call
it before or after `AddRabbitMq`; callers keep injecting `IMessagePublisher`.

- **Retry**: broker and connection errors (`RabbitMQClientException`, `IOException`, `TimeoutException`) are
  retried with exponential backoff and jitter. Anything else (e.g. a message that cannot be serialized) fails at
  once.
- **Circuit breaker**: when at least half of the publishes in the last 30 s failed (and there were at least 5),
  publishes fail at once with `BrokenCircuitException` for 30 s instead of waiting on a broker that is down.

| Option | Default | Meaning |
|---|---|---|
| `MaxRetryAttempts` | `3` | Retries after the first try. `0` = no retries |
| `RetryDelay` | `1 s` | First retry delay; doubles each time |
| `BreakerFailureRatio` | `0.5` | Share of failed publishes that opens the circuit |
| `BreakerMinimumThroughput` | `5` | Publishes needed in the window before the circuit can open |
| `SamplingDuration` | `30 s` | The window failures are counted in |
| `BreakDuration` | `30 s` | How long publishes fail at once |

## How it plugs in

The core calls an `IDeliveryStrategy` for every readable message; this library's strategy adds the retries and the
circuit breaker. Another policy can be written the same way and registered with the core's
`AddRabbitMqConsumer(subscription, strategyFactory)` overload.

## Tests

`tests/RabbitMqAdapter.Reliability.Tests`: the circuit breaker and the publisher pipeline as unit tests, and
retries, the DLQ and the pause against a real broker (Testcontainers; needs Docker).
