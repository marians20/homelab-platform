namespace HomeAssistantBridge.Abstractions;

/// <summary>
/// Extra source of logical sensor id to Home Assistant entity id mappings, such as a sensor catalog
/// kept in a database. The reader asks it only for ids that <c>HomeAssistant:Sensors</c> does not map.
/// </summary>
public interface ISensorEntityMap
{
    /// <summary>Finds the entity ids of the given logical sensor ids, in one batch.</summary>
    /// <param name="ids">The logical ids to resolve.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>
    /// The entity id of each id this map knows, keyed by the requested <see cref="SensorId"/>.
    /// Ids it does not know are left out.
    /// </returns>
    Task<IReadOnlyDictionary<SensorId, string>> FindEntityIdsAsync(
        IReadOnlyCollection<SensorId> ids,
        CancellationToken cancellationToken = default);
}
