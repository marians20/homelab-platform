using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge;

/// <summary>
/// <see cref="ISensorReader"/> backed by the Home Assistant REST API.
/// Logical sensor ids are resolved to entity ids through <see cref="HomeAssistantOptions.Sensors"/>,
/// which is read on every call so configuration reloads take effect without a restart, and then
/// through any registered <see cref="ISensorEntityMap"/>, in registration order.
/// </summary>
internal sealed class HomeAssistantSensorReader(
    HomeAssistantClient client,
    IOptionsMonitor<HomeAssistantOptions> options,
    IEnumerable<ISensorEntityMap> maps) : ISensorReader
{
    /// <summary>
    /// From this many distinct sensors upwards, one <c>GET /api/states</c> (all entities)
    /// is cheaper than one request per sensor.
    /// </summary>
    internal const int BulkThreshold = 4;

    public async Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default)
    {
        var entityId = await ResolveEntityIdAsync(id, cancellationToken);

        var state = await WithSensorId(id, () => client.GetStateAsync(entityId, cancellationToken))
            ?? throw NotFound(id, entityId);

        return HaStateMapper.ToReading(id, state);
    }

    /// <summary>
    /// Returns one reading per requested id, in request order. Fails as a whole if any id is
    /// not configured or not found, so callers never silently get a partial result.
    /// </summary>
    public async Task<IReadOnlyList<SensorReading>> GetManyAsync(
        IEnumerable<SensorId> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var idList = ids.ToList();
        if (idList.Count == 0)
        {
            return [];
        }

        // Resolve everything up front: a mapping error should not cost a call to Home Assistant.
        var entityIds = await ResolveEntityIdsAsync(idList, cancellationToken);
        var requested = idList.Select(id => (Id: id, EntityId: entityIds[id])).ToList();

        var distinctEntities = requested.Select(r => r.EntityId).Distinct(StringComparer.Ordinal).ToList();
        var states = distinctEntities.Count >= BulkThreshold
            ? await FetchBulkAsync(cancellationToken)
            : await FetchIndividuallyAsync(distinctEntities, cancellationToken);

        return requested
            .Select(r => states.TryGetValue(r.EntityId, out var state)
                ? HaStateMapper.ToReading(r.Id, state)
                : throw NotFound(r.Id, r.EntityId))
            .ToList();
    }

    /// <summary>
    /// Returns the sensor's state changes between <paramref name="from"/> and <paramref name="to"/>,
    /// oldest first. The first point is the state that was current at <paramref name="from"/>,
    /// so its timestamp can be earlier than <paramref name="from"/>.
    /// </summary>
    public async Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        if (from >= to)
        {
            throw new ArgumentException($"'{nameof(from)}' ({from:O}) must be earlier than '{nameof(to)}' ({to:O}).", nameof(from));
        }

        var entityId = await ResolveEntityIdAsync(id, cancellationToken);

        return await WithSensorId(id, async () =>
        {
            var entries = await client.GetHistoryAsync(entityId, from, to, cancellationToken);
            if (entries.Count == 0)
            {
                // HA answers [] both for "no history" and "no such entity"; tell them apart like GetAsync does.
                _ = await client.GetStateAsync(entityId, cancellationToken) ?? throw NotFound(id, entityId);
                return (IReadOnlyList<HistoryPoint>)[];
            }

            return entries
                .Select(HaStateMapper.ToHistoryPoint)
                .OrderBy(p => p.Timestamp)
                .ToList();
        });
    }

    /// <summary>
    /// Asks Home Assistant to refresh the sensor (<c>homeassistant.update_entity</c>). Integrations that poll their
    /// device read it again; ones the device pushes to keep their last value.
    /// </summary>
    internal async Task RefreshAsync(SensorId id, CancellationToken cancellationToken = default)
    {
        var entityId = await ResolveEntityIdAsync(id, cancellationToken);
        await WithSensorId(id, () => client.CallServiceAsync("homeassistant", "update_entity", entityId, cancellationToken));
    }

    /// <summary>Attaches the logical sensor id to failures raised by the client.</summary>
    private static async Task<T> WithSensorId<T>(SensorId id, Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (SensorReadException ex) when (ex.SensorId is null)
        {
            throw new SensorReadException(ex.Failure, $"Sensor '{id}': {ex.Message}", id, ex);
        }
    }

    private static SensorReadException NotFound(SensorId id, string entityId) =>
        new(SensorReadFailure.NotFound, $"Sensor '{id}' maps to entity '{entityId}', which Home Assistant does not know.", id);

    private async Task<Dictionary<string, HaState>> FetchBulkAsync(CancellationToken cancellationToken)
    {
        var all = await client.GetStatesAsync(cancellationToken);
        var byEntity = new Dictionary<string, HaState>(all.Count, StringComparer.Ordinal);
        foreach (var state in all)
        {
            byEntity.TryAdd(state.EntityId, state);
        }

        return byEntity;
    }

    private async Task<Dictionary<string, HaState>> FetchIndividuallyAsync(
        IReadOnlyList<string> entityIds,
        CancellationToken cancellationToken)
    {
        var states = await Task.WhenAll(entityIds.Select(e => client.GetStateAsync(e, cancellationToken)));

        var byEntity = new Dictionary<string, HaState>(StringComparer.Ordinal);
        for (var i = 0; i < entityIds.Count; i++)
        {
            if (states[i] is { } state)
            {
                byEntity[entityIds[i]] = state;
            }
        }

        return byEntity;
    }

    private async Task<string> ResolveEntityIdAsync(SensorId id, CancellationToken cancellationToken) =>
        (await ResolveEntityIdsAsync([id], cancellationToken))[id];

    /// <summary>
    /// Maps every id to its entity id: configuration first, then the extra maps for what is left.
    /// Throws <see cref="SensorReadFailure.NotConfigured"/> for the first id nobody maps.
    /// </summary>
    private async Task<Dictionary<SensorId, string>> ResolveEntityIdsAsync(
        IReadOnlyList<SensorId> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Any(id => id.Value is null))
        {
            throw new ArgumentException("Sensor id must not be default.", nameof(ids));
        }

        var configured = options.CurrentValue.Sensors;
        var resolved = new Dictionary<SensorId, string>();
        foreach (var id in ids)
        {
            if (configured.TryGetValue(id.Value, out var entityId) && !string.IsNullOrWhiteSpace(entityId))
            {
                resolved[id] = entityId.Trim();
            }
        }

        foreach (var map in maps)
        {
            var pending = ids.Where(id => !resolved.ContainsKey(id)).Distinct().ToList();
            if (pending.Count == 0)
            {
                break;
            }

            foreach (var (id, entityId) in await map.FindEntityIdsAsync(pending, cancellationToken))
            {
                if (!string.IsNullOrWhiteSpace(entityId))
                {
                    resolved.TryAdd(id, entityId.Trim());
                }
            }
        }

        var unmapped = ids.FirstOrDefault(id => !resolved.ContainsKey(id));
        if (unmapped.Value is not null)
        {
            throw new SensorReadException(
                SensorReadFailure.NotConfigured,
                $"Sensor '{unmapped}' is not mapped to a Home Assistant entity. Add it under HomeAssistant:Sensors or to the sensor catalog.",
                unmapped);
        }

        return resolved;
    }
}
