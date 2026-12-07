using HomeAssistantBridge.Abstractions;

namespace SensorCatalog;

/// <summary>The temperature sensors found in Home Assistant, kept in the database.</summary>
public interface ISensorCatalog
{
    /// <summary>
    /// Lists the temperature sensors of Home Assistant and brings the catalog in line: new sensors are added
    /// enabled, known ones are refreshed, and ones that are gone are flagged as missing, never deleted.
    /// </summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>What the run changed.</returns>
    /// <exception cref="SensorReadException">Home Assistant could not be queried.</exception>
    Task<DiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists every sensor in the catalog with its current reading, ordered by area and name.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The sensors; missing ones carry no reading.</returns>
    /// <exception cref="SensorReadException">A reading could not be taken.</exception>
    Task<IReadOnlyList<CatalogSensor>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists the ids of the sensors to poll: enabled and not missing.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The sensor ids, ordered.</returns>
    Task<IReadOnlyList<SensorId>> GetPolledSensorIdsAsync(CancellationToken cancellationToken = default);
}
