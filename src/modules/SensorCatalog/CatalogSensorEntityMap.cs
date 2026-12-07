using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace SensorCatalog;

/// <summary>Resolves logical sensor ids to entity ids from the catalog, so the reader can read catalog sensors.</summary>
internal sealed class CatalogSensorEntityMap(IDbContextFactory<HomelabDbContext> dbFactory) : ISensorEntityMap
{
    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<SensorId, string>> FindEntityIdsAsync(
        IReadOnlyCollection<SensorId> ids,
        CancellationToken cancellationToken = default)
    {
        var logicalIds = ids.Select(id => id.Value).ToList();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.TemperatureSensors.AsNoTracking()
            .Where(s => logicalIds.Contains(s.LogicalId))
            .Select(s => new { s.LogicalId, s.EntityId })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => new SensorId(r.LogicalId), r => r.EntityId);
    }
}
