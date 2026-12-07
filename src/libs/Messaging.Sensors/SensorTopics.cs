using RabbitMqAdapter;

namespace Messaging.Sensors;

/// <summary>
/// Where sensor messages travel: one topic exchange, with the message type first in the routing key
/// (<c>reading.{sensorId}</c>, <c>status.{sensorId}</c>). Sensor ids may contain dots, so a binding selects a
/// message type with <c>#</c>, never <c>*</c>.
/// </summary>
public static class SensorTopics
{
    public const string Exchange = "sensors";

    /// <summary>Routing key of a <see cref="SensorReadingMessage"/>.</summary>
    /// <param name="sensorId">The logical sensor id.</param>
    /// <returns><c>reading.{sensorId}</c>.</returns>
    public static string Reading(string sensorId) => $"reading.{Required(sensorId)}";

    /// <summary>Routing key of a <see cref="SensorStatusChangedMessage"/>.</summary>
    /// <param name="sensorId">The logical sensor id.</param>
    /// <returns><c>status.{sensorId}</c>.</returns>
    public static string StatusChanged(string sensorId) => $"status.{Required(sensorId)}";

    /// <summary>A subscription to <see cref="SensorReadingMessage"/>s, for <c>AddRabbitMqConsumer</c> or <c>AddReliableRabbitMqConsumer</c>.</summary>
    /// <param name="queue">The consumer's own queue, e.g. <c>api.sensor-readings</c>.</param>
    /// <param name="sensorId">Only this sensor's readings; every sensor when <see langword="null"/>.</param>
    /// <returns>The subscription.</returns>
    public static MessageSubscription Readings(string queue, string? sensorId = null) =>
        new(Exchange, queue, sensorId is null ? "reading.#" : Reading(sensorId));

    /// <summary>A subscription to <see cref="SensorStatusChangedMessage"/>s, for <c>AddRabbitMqConsumer</c> or <c>AddReliableRabbitMqConsumer</c>.</summary>
    /// <param name="queue">The consumer's own queue, e.g. <c>api.sensor-status</c>.</param>
    /// <param name="sensorId">Only this sensor's changes; every sensor when <see langword="null"/>.</param>
    /// <returns>The subscription.</returns>
    public static MessageSubscription StatusChanges(string queue, string? sensorId = null) =>
        new(Exchange, queue, sensorId is null ? "status.#" : StatusChanged(sensorId));

    private static string Required(string sensorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sensorId);
        return sensorId;
    }
}
