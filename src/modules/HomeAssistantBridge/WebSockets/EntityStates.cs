using System.Text.Json;
using HomeAssistantBridge.Dtos;

namespace HomeAssistantBridge.WebSockets;

/// <summary>
/// The full state of each entity a <c>subscribe_entities</c> subscription reports, rebuilt from its compressed
/// events: <c>a</c> adds entities with their whole state, <c>c</c> changes some fields of one, <c>r</c> removes one.
/// </summary>
/// <remarks>
/// A compressed state is <c>s</c> (state), <c>a</c> (attributes), <c>lc</c> (last changed) and <c>lu</c> (last
/// updated, only when it differs from <c>lc</c>), with times in Unix seconds. A change carries the fields that changed
/// under <c>+</c> and the attributes removed under <c>-</c>.
/// </remarks>
internal sealed class EntityStates
{
    private readonly Dictionary<string, HaState> _states = new(StringComparer.Ordinal);

    /// <summary>Applies one event, and returns the states it set or changed.</summary>
    public IReadOnlyList<HaState> Apply(JsonElement message)
    {
        var changed = new List<HaState>();

        foreach (var entity in Properties(message, "a"))
        {
            changed.Add(_states[entity.Name] = FromCompressed(entity.Name, entity.Value));
        }

        foreach (var entity in Properties(message, "c"))
        {
            if (_states.TryGetValue(entity.Name, out var old))
            {
                changed.Add(_states[entity.Name] = WithChange(old, entity.Value));
            }
        }

        if (message.TryGetProperty("r", out var removed) && removed.ValueKind == JsonValueKind.Array)
        {
            foreach (var entityId in removed.EnumerateArray())
            {
                _states.Remove(entityId.GetString() ?? string.Empty);
            }
        }

        return changed;
    }

    private static HaState FromCompressed(string entityId, JsonElement state)
    {
        var lastChanged = Time(state, "lc") ?? DateTimeOffset.UnixEpoch;
        return new HaState(
            entityId,
            Text(state, "s") ?? "unknown",
            Properties(state, "a").ToDictionary(p => p.Name, p => p.Value.Clone()),
            lastChanged,
            Time(state, "lu") ?? lastChanged);
    }

    private static HaState WithChange(HaState state, JsonElement change)
    {
        if (change.TryGetProperty("+", out var added))
        {
            if (Text(added, "s") is { } value)
            {
                state = state with { State = value };
            }

            if (Time(added, "lc") is { } lastChanged)
            {
                state = state with { LastChanged = lastChanged, LastUpdated = lastChanged };
            }

            if (Time(added, "lu") is { } lastUpdated)
            {
                state = state with { LastUpdated = lastUpdated };
            }

            var attributes = Properties(added, "a").ToList();
            if (attributes.Count > 0)
            {
                var merged = new Dictionary<string, JsonElement>(state.Attributes ?? []);
                foreach (var attribute in attributes)
                {
                    merged[attribute.Name] = attribute.Value.Clone();
                }

                state = state with { Attributes = merged };
            }
        }

        if (change.TryGetProperty("-", out var removed)
            && removed.TryGetProperty("a", out var keys)
            && keys.ValueKind == JsonValueKind.Array)
        {
            var remaining = new Dictionary<string, JsonElement>(state.Attributes ?? []);
            foreach (var key in keys.EnumerateArray())
            {
                remaining.Remove(key.GetString() ?? string.Empty);
            }

            state = state with { Attributes = remaining };
        }

        return state;
    }

    private static IEnumerable<JsonProperty> Properties(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value.EnumerateObject()
            : [];

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? Time(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.UnixEpoch.AddTicks((long)Math.Round(value.GetDouble() * TimeSpan.TicksPerSecond))
            : null;
}
