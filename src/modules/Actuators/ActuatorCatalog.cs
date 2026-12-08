using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Actuators;

internal sealed class ActuatorCatalog(
    IDbContextFactory<HomelabDbContext> dbFactory,
    IDeviceCatalog devices,
    ISwitchController switches,
    TimeProvider time,
    ILogger<ActuatorCatalog> logger) : IActuatorCatalog
{
    private const string SwitchPrefix = "switch.";

    /// <inheritdoc />
    public async Task<ActuatorDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var found = (await devices.ListDevicesAsync(cancellationToken))
            .SelectMany(d => d.Entities, (device, entity) => (Device: device, Entity: entity))
            .Where(x => x.Entity.Domain == "switch" && x.Entity.EntityId.StartsWith(SwitchPrefix, StringComparison.Ordinal))
            .GroupBy(x => x.Entity.EntityId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var known = await db.Actuators.ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        int added = 0, updated = 0, missing = 0;

        foreach (var actuator in known)
        {
            if (found.Remove(actuator.EntityId, out var match))
            {
                updated += Refresh(actuator, match.Device, match.Entity, now) ? 1 : 0;
            }
            else if (!actuator.Missing)
            {
                actuator.Missing = true;
                missing++;
            }
        }

        foreach (var (device, entity) in found.Values)
        {
            db.Actuators.Add(new Actuator
            {
                LogicalId = LogicalIdOf(entity.EntityId),
                EntityId = entity.EntityId,
                Name = entity.Name,
                Area = device.Area,
                FirstSeenAt = now,
                LastSeenAt = now,
            });
            added++;
        }

        await db.SaveChangesAsync(cancellationToken);

        var result = new ActuatorDiscoveryResult(added, updated, missing, known.Count + added);
        logger.LogInformation(
            "Actuator discovery: {Added} added, {Updated} updated, {Missing} missing, {Total} actuators",
            result.Added,
            result.Updated,
            result.Missing,
            result.Total);
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ActuatorInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        List<Actuator> actuators;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            actuators = await db.Actuators.AsNoTracking()
                .OrderBy(a => a.Area).ThenBy(a => a.Name)
                .ToListAsync(cancellationToken);
        }

        var present = actuators.Where(a => !a.Missing).Select(a => a.EntityId).ToList();
        var states = await switches.GetStatesAsync(present, cancellationToken);
        return actuators.Select(a => ToInfo(a, a.Missing ? null : states.GetValueOrDefault(a.EntityId))).ToList();
    }

    /// <inheritdoc />
    public async Task<ActuatorInfo> SetKindAsync(string id, ActuatorKind? kind, CancellationToken cancellationToken = default)
    {
        Actuator actuator;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            actuator = await db.Actuators.SingleOrDefaultAsync(a => a.LogicalId == id, cancellationToken)
                ?? throw new ActuatorNotFoundException(id);
            actuator.Kind = kind;
            await db.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation("Actuator {ActuatorId} ({EntityId}) is now kind {Kind}", id, actuator.EntityId, kind?.ToString() ?? "none");
        return await WithStateAsync(actuator, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ActuatorInfo> SwitchAsync(string id, bool on, CancellationToken cancellationToken = default)
    {
        var actuator = await FindAsync(id, cancellationToken);
        var state = await switches.SetAsync(actuator.EntityId, on, cancellationToken);

        logger.LogInformation(
            "Actuator {ActuatorId} ({EntityId}, {Kind}) turned {Requested}; Home Assistant reports {State}",
            id,
            actuator.EntityId,
            actuator.Kind?.ToString() ?? "no kind",
            on ? "on" : "off",
            state);
        return ToInfo(actuator, state);
    }

    /// <summary><c>switch.centrala</c> becomes <c>centrala</c>; object ids are <c>[a-z0-9_]</c>, so ids stay unique.</summary>
    internal static string LogicalIdOf(string entityId) => entityId[SwitchPrefix.Length..].Replace('_', '-');

    private static ActuatorInfo ToInfo(Actuator a, SwitchState? state) =>
        new(a.LogicalId, a.EntityId, a.Name, a.Area, a.Kind, a.Missing, a.FirstSeenAt, a.LastSeenAt, state);

    /// <summary>Marks the switch as seen now and copies what may have changed. Returns whether anything did.</summary>
    private static bool Refresh(Actuator actuator, Device device, DeviceEntity entity, DateTimeOffset now)
    {
        var changed = actuator.Missing || actuator.Name != entity.Name || actuator.Area != device.Area;

        actuator.Missing = false;
        actuator.Name = entity.Name;
        actuator.Area = device.Area;
        actuator.LastSeenAt = now;
        return changed;
    }

    private async Task<Actuator> FindAsync(string id, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Actuators.AsNoTracking().SingleOrDefaultAsync(a => a.LogicalId == id, cancellationToken)
            ?? throw new ActuatorNotFoundException(id);
    }

    private async Task<ActuatorInfo> WithStateAsync(Actuator actuator, CancellationToken cancellationToken)
    {
        if (actuator.Missing)
        {
            return ToInfo(actuator, null);
        }

        var states = await switches.GetStatesAsync([actuator.EntityId], cancellationToken);
        return ToInfo(actuator, states.GetValueOrDefault(actuator.EntityId));
    }
}
