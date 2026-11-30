namespace HomeAssistantBridge.Abstractions;

/// <summary>
/// Port for reading sensor data from an external source.
/// Implementations throw <see cref="SensorReadException"/> for every failure.
/// </summary>
public interface ISensorReader
{
    Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SensorReading>> GetManyAsync(
        IEnumerable<SensorId> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default);
}
