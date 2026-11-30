using System.Text.Json;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;
using HomeAssistantBridge.WebSockets;

namespace HomeAssistantBridge;

/// <summary>
/// <see cref="IDeviceCatalog"/> built from Home Assistant's device, entity and area registries plus the
/// current states, all fetched in parallel over one WebSocket connection.
/// </summary>
internal sealed class HomeAssistantDeviceCatalog(HomeAssistantWebSocketClient webSocket) : IDeviceCatalog
{
    public async Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default)
    {
        var devicesTask = webSocket.SendCommandAsync(
            "config/device_registry/list", HaJsonContext.Default.ListHaDeviceEntry, cancellationToken);
        var entitiesTask = webSocket.SendCommandAsync(
            "config/entity_registry/list", HaJsonContext.Default.ListHaEntityEntry, cancellationToken);
        var areasTask = webSocket.SendCommandAsync(
            "config/area_registry/list", HaJsonContext.Default.ListHaAreaEntry, cancellationToken);
        var statesTask = webSocket.SendCommandAsync(
            "get_states", HaJsonContext.Default.ListHaState, cancellationToken);

        await Task.WhenAll(devicesTask, entitiesTask, areasTask, statesTask);

        return Build(devicesTask.Result, entitiesTask.Result, areasTask.Result, statesTask.Result);
    }

    internal static IReadOnlyList<Device> Build(
        IEnumerable<HaDeviceEntry> devices,
        IEnumerable<HaEntityEntry> entities,
        IEnumerable<HaAreaEntry> areas,
        IEnumerable<HaState> states)
    {
        var areaNames = areas
            .GroupBy(a => a.AreaId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.Ordinal);

        var statesById = states
            .GroupBy(s => s.EntityId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var entitiesByDevice = entities
            .Where(e => e.DeviceId is not null && e.DisabledBy is null)
            .ToLookup(e => e.DeviceId!, StringComparer.Ordinal);

        return devices
            .Where(d => d.DisabledBy is null)
            .Select(d => new Device(
                d.Id,
                FirstNonEmpty(d.NameByUser, d.Name) ?? d.Id,
                d.Manufacturer,
                d.Model,
                d.AreaId is not null ? areaNames.GetValueOrDefault(d.AreaId) : null,
                entitiesByDevice[d.Id]
                    .OrderBy(e => e.EntityId, StringComparer.Ordinal)
                    .Select(e => ToEntity(e, statesById.GetValueOrDefault(e.EntityId)))
                    .ToList()))
            .OrderBy(d => d.Area is null) // devices without an area last
            .ThenBy(d => d.Area, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static DeviceEntity ToEntity(HaEntityEntry entry, HaState? state)
    {
        var dot = entry.EntityId.IndexOf('.');
        return new DeviceEntity(
            entry.EntityId,
            FirstNonEmpty(Attribute(state, "friendly_name"), entry.Name, entry.OriginalName) ?? entry.EntityId,
            dot > 0 ? entry.EntityId[..dot] : entry.EntityId,
            Attribute(state, "device_class"),
            Attribute(state, "unit_of_measurement"),
            state?.State);
    }

    private static string? Attribute(HaState? state, string name) =>
        state?.Attributes is not null
        && state.Attributes.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
