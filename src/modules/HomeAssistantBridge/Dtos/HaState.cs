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

/// <summary>
/// One entry of <c>GET /api/history/period</c> with <c>minimal_response</c>: only the first entry per entity
/// is a full state, later ones carry just <c>state</c> and <c>last_changed</c>.
/// </summary>
internal sealed record HaHistoryEntry(
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("last_changed")] DateTimeOffset? LastChanged,
    [property: JsonPropertyName("last_updated")] DateTimeOffset? LastUpdated);

/// <summary>Body of <c>POST /api/services/{domain}/{service}</c> for one entity.</summary>
internal sealed record HaServiceCall(
    [property: JsonPropertyName("entity_id")] string EntityId);

[JsonSerializable(typeof(HaState))]
[JsonSerializable(typeof(HaServiceCall))]
[JsonSerializable(typeof(List<HaState>))]
[JsonSerializable(typeof(List<List<HaHistoryEntry>>))]
[JsonSerializable(typeof(List<HaDeviceEntry>))]
[JsonSerializable(typeof(List<HaEntityEntry>))]
[JsonSerializable(typeof(List<HaAreaEntry>))]
[JsonSerializable(typeof(HaApiStatus))]
internal sealed partial class HaJsonContext : JsonSerializerContext;
