using System.Text.Json.Serialization;

namespace HomeAssistantBridge.Dtos;

/// <summary>Entry of WebSocket <c>config/device_registry/list</c> (only the fields used).</summary>
internal sealed record HaDeviceEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("name_by_user")] string? NameByUser,
    [property: JsonPropertyName("manufacturer")] string? Manufacturer,
    [property: JsonPropertyName("model")] string? Model,
    [property: JsonPropertyName("area_id")] string? AreaId,
    [property: JsonPropertyName("disabled_by")] string? DisabledBy);

/// <summary>Entry of WebSocket <c>config/entity_registry/list</c> (only the fields used).</summary>
internal sealed record HaEntityEntry(
    [property: JsonPropertyName("entity_id")] string EntityId,
    [property: JsonPropertyName("device_id")] string? DeviceId,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("original_name")] string? OriginalName,
    [property: JsonPropertyName("disabled_by")] string? DisabledBy);

/// <summary>Entry of WebSocket <c>config/area_registry/list</c> (only the fields used).</summary>
internal sealed record HaAreaEntry(
    [property: JsonPropertyName("area_id")] string AreaId,
    [property: JsonPropertyName("name")] string Name);
