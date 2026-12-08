using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;

namespace HomeAssistantBridge;

internal sealed class HomeAssistantSwitchController(HomeAssistantClient client) : ISwitchController
{
    private const string Domain = "switch";

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, SwitchState>> GetStatesAsync(
        IReadOnlyCollection<string> entityIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entityIds);
        if (entityIds.Count == 0)
        {
            return new Dictionary<string, SwitchState>();
        }

        var wanted = entityIds.ToHashSet(StringComparer.Ordinal);
        var states = await client.GetStatesAsync(cancellationToken);
        return states
            .Where(s => wanted.Contains(s.EntityId))
            .GroupBy(s => s.EntityId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => ToSwitchState(g.First()), StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public async Task<SwitchState> SetAsync(string entityId, bool on, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(entityId) || !entityId.StartsWith(Domain + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{entityId}' is not a switch entity (switch.*).", nameof(entityId));
        }

        // The service answers 200 even for an entity it does not know, so check first.
        _ = await client.GetStateAsync(entityId, cancellationToken)
            ?? throw new SensorReadException(SensorReadFailure.NotFound, $"Home Assistant does not know '{entityId}'.");

        var changed = await client.CallServiceAsync(Domain, on ? "turn_on" : "turn_off", entityId, cancellationToken);
        var state = changed.FirstOrDefault(s => s.EntityId == entityId)
            ?? await client.GetStateAsync(entityId, cancellationToken);

        return state is null ? SwitchState.Unknown : ToSwitchState(state);
    }

    private static SwitchState ToSwitchState(HaState state) => state.State switch
    {
        "on" => SwitchState.On,
        "off" => SwitchState.Off,
        "unavailable" => SwitchState.Unavailable,
        _ => SwitchState.Unknown,
    };
}
