namespace HomeAssistantBridge.Abstractions;

/// <summary>
/// Port for sensor readings pushed by the source as they change, instead of read on request.
/// </summary>
public interface ISensorReadingStream
{
    /// <summary>
    /// Streams the readings of the given sensors: first the current reading of each, then a new one whenever a sensor's
    /// state changes. Readings are checked for plausibility like <see cref="ISensorReader"/>'s.
    /// </summary>
    /// <param name="ids">The sensors to watch.</param>
    /// <param name="cancellationToken">Stops watching.</param>
    /// <returns>The readings, for as long as the connection to the source lasts.</returns>
    /// <exception cref="SensorReadException">
    /// A sensor is not mapped, or the subscription was refused or ended because the connection dropped
    /// (<see cref="SensorReadFailure.Transient"/>): call again to resume.
    /// </exception>
    IAsyncEnumerable<SensorReading> WatchAsync(
        IReadOnlyCollection<SensorId> ids,
        CancellationToken cancellationToken = default);
}
