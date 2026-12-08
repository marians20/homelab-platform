using HomeAssistantBridge.Abstractions;

namespace Actuators.Tests;

/// <summary>A Home Assistant device list the test sets.</summary>
public sealed class FakeDeviceCatalog : IDeviceCatalog
{
    public List<Device> Devices { get; } = [];

    public Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Device>>(Devices);
}

/// <summary>Switches with states the test sets; records what it was asked.</summary>
public sealed class FakeSwitchController : ISwitchController
{
    public Dictionary<string, SwitchState> States { get; } = [];

    public List<IReadOnlyCollection<string>> StateRequests { get; } = [];

    public List<(string EntityId, bool On)> Sets { get; } = [];

    public Task<IReadOnlyDictionary<string, SwitchState>> GetStatesAsync(
        IReadOnlyCollection<string> entityIds,
        CancellationToken cancellationToken = default)
    {
        StateRequests.Add(entityIds);
        IReadOnlyDictionary<string, SwitchState> found = entityIds
            .Where(States.ContainsKey)
            .ToDictionary(id => id, id => States[id]);
        return Task.FromResult(found);
    }

    public Task<SwitchState> SetAsync(string entityId, bool on, CancellationToken cancellationToken = default)
    {
        Sets.Add((entityId, on));
        States[entityId] = on ? SwitchState.On : SwitchState.Off;
        return Task.FromResult(States[entityId]);
    }
}

/// <summary>A clock the test moves by hand.</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}
