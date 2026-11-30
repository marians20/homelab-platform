using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeAssistantBridge.Dtos;

/// <summary>Wire format of <c>GET /api/states/{entity_id}</c>.</summary>
internal sealed record HaState(
    [property: JsonPropertyName("entity_id")] string EntityId,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("attributes")] Dictionary<string, JsonElement>? Attributes,
    [property: JsonPropertyName("last_changed")] DateTimeOffset LastChanged,
    [property: JsonPropertyName("last_updated")] DateTimeOffset LastUpdated);

/// <summary>Wire format of <c>GET /api/</c>.</summary>
internal sealed record HaApiStatus(
    [property: JsonPropertyName("message")] string? Message);

[JsonSerializable(typeof(HaState))]
[JsonSerializable(typeof(List<HaState>))]
[JsonSerializable(typeof(HaApiStatus))]
internal sealed partial class HaJsonContext : JsonSerializerContext;
