using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge.Tests;

/// <summary>An <see cref="ISensorEntityMap"/> over a fixed dictionary that records what it was asked.</summary>
internal sealed class FakeSensorEntityMap(Dictionary<string, string> entities) : ISensorEntityMap
{
    public List<IReadOnlyCollection<SensorId>> Calls { get; } = [];

    public Task<IReadOnlyDictionary<SensorId, string>> FindEntityIdsAsync(
        IReadOnlyCollection<SensorId> ids,
        CancellationToken cancellationToken = default)
    {
        Calls.Add(ids);
        IReadOnlyDictionary<SensorId, string> found = ids
            .Where(id => entities.ContainsKey(id.Value))
            .ToDictionary(id => id, id => entities[id.Value]);
        return Task.FromResult(found);
    }
}
