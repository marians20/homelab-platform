namespace HomeAssistantBridge.Abstractions;

/// <summary>
/// Port for discovering which devices and entities an external source has.
/// Unlike <see cref="ISensorReader"/>, results carry the source's own entity ids: discovery is how
/// you find the ids to map to logical <see cref="SensorId"/>s.
/// Implementations throw <see cref="SensorReadException"/> for every failure.
/// </summary>
public interface IDeviceCatalog
{
    /// <summary>
    /// Lists enabled devices with their enabled entities, ordered by area and name.
    /// Entities that do not belong to a device (helpers, templates, ...) are not included.
    /// </summary>
    Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default);
}
