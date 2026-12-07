namespace RabbitMqAdapter;

/// <summary>Where a consumer reads from.</summary>
/// <param name="Exchange">The topic exchange the queue is bound to.</param>
/// <param name="Queue">The queue, owned by this consumer. Two apps sharing a queue split its messages between them.</param>
/// <param name="RoutingKey">The binding pattern, e.g. <c>sensor.#</c>. <c>#</c> receives everything.</param>
/// <param name="PrefetchCount">How many unacknowledged messages the consumer holds at once.</param>
public sealed record MessageSubscription(string Exchange, string Queue, string RoutingKey = "#", ushort PrefetchCount = 10);
