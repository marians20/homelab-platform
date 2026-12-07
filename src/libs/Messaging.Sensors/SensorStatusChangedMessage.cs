namespace Messaging.Sensors;

/// <summary>A sensor's status changed, e.g. it went <see cref="SensorState.Unavailable"/> or came back.</summary>
/// <remarks>Routing key <c>status.{SensorId}</c>. Add fields only; never rename or remove them.</remarks>
/// <param name="SensorId">The logical sensor id, e.g. <c>living-room.temperature</c>.</param>
/// <param name="PreviousStatus">The status before the change.</param>
/// <param name="Status">The status now.</param>
/// <param name="ChangedAt">When the change happened, as the source reported it.</param>
public sealed record SensorStatusChangedMessage(
    string SensorId,
    SensorState PreviousStatus,
    SensorState Status,
    DateTimeOffset ChangedAt);
