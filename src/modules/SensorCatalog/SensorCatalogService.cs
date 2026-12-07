using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace SensorCatalog;

internal sealed class SensorCatalogService(
    IDbContextFactory<HomelabDbContext> dbFactory,
    IDeviceCatalog devices,
    ISensorReader reader,
    TimeProvider time,
    ILogger<SensorCatalogService> logger) : ISensorCatalog
{
    /// <inheritdoc />
    public async Task<DiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var found = TemperatureEntities.From(await devices.ListDevicesAsync(cancellationToken))
            .ToDictionary(x => x.Entity.EntityId, StringComparer.Ordinal);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var known = await db.TemperatureSensors.ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        int added = 0, updated = 0, missing = 0;

        foreach (var sensor in known)
        {
            if (found.Remove(sensor.EntityId, out var match))
            {
                updated += Refresh(sensor, match.Device, match.Entity, now) ? 1 : 0;
            }
            else if (!sensor.Missing)
            {
                sensor.Missing = true;
                missing++;
            }
        }

        foreach (var (device, entity) in found.Values)
        {
            db.TemperatureSensors.Add(new TemperatureSensor
            {
                LogicalId = TemperatureEntities.LogicalIdOf(entity.EntityId),
                EntityId = entity.EntityId,
                Name = entity.Name,
                Area = device.Area,
                Unit = entity.Unit,
                Enabled = true,
                FirstSeenAt = now,
                LastSeenAt = now,
            });
            added++;
        }

        await db.SaveChangesAsync(cancellationToken);

        var result = new DiscoveryResult(added, updated, missing, known.Count + added);
        logger.LogInformation(
            "Sensor discovery: {Added} added, {Updated} updated, {Missing} missing, {Total} in the catalog",
            result.Added,
            result.Updated,
            result.Missing,
            result.Total);
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogSensor>> ListAsync(CancellationToken cancellationToken = default)
    {
        List<TemperatureSensor> sensors;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            sensors = await db.TemperatureSensors.AsNoTracking()
                .OrderBy(s => s.Area).ThenBy(s => s.Name)
                .ToListAsync(cancellationToken);
        }

        var present = sensors.Where(s => !s.Missing).Select(s => new SensorId(s.LogicalId)).ToList();
        var readings = (await reader.GetManyAsync(present, cancellationToken)).ToDictionary(r => r.Id);

        return sensors
            .Select(s => new CatalogSensor(
                s.LogicalId,
                s.EntityId,
                s.Name,
                s.Area,
                s.Enabled,
                s.Missing,
                s.FirstSeenAt,
                s.LastSeenAt,
                readings.GetValueOrDefault(s.LogicalId)))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SensorId>> GetPolledSensorIdsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await db.TemperatureSensors.AsNoTracking()
            .Where(s => s.Enabled && !s.Missing)
            .OrderBy(s => s.LogicalId)
            .Select(s => s.LogicalId)
            .ToListAsync(cancellationToken);

        return ids.Select(id => new SensorId(id)).ToList();
    }

    /// <summary>Marks the sensor as seen now and copies what may have changed. Returns whether anything did.</summary>
    private static bool Refresh(TemperatureSensor sensor, Device device, DeviceEntity entity, DateTimeOffset now)
    {
        var changed = sensor.Missing
            || sensor.Name != entity.Name
            || sensor.Area != device.Area
            || sensor.Unit != entity.Unit;

        sensor.Missing = false;
        sensor.Name = entity.Name;
        sensor.Area = device.Area;
        sensor.Unit = entity.Unit;
        sensor.LastSeenAt = now;
        return changed;
    }
}
