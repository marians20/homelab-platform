using HomeAssistantBridge.Abstractions;

namespace Heating.Tests;

/// <summary>Temperature readings the test sets; a sensor without one is Unavailable.</summary>
public sealed class FakeSensorReader(FakeTimeProvider time) : ISensorReader
{
    public Dictionary<string, (double? Value, DateTimeOffset? At)> Readings { get; } = [];

    public SensorReadException? Failure { get; set; }

    public Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<SensorReading>> GetManyAsync(IEnumerable<SensorId> ids, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        IReadOnlyList<SensorReading> readings = ids.Select(Read).ToList();
        return Task.FromResult(readings);
    }

    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    private SensorReading Read(SensorId id)
    {
        if (!Readings.TryGetValue(id.Value, out var reading) || reading.Value is null)
        {
            return new SensorReading(id, null, null, "°C", SensorStatus.Unavailable, time.Now, time.Now);
        }

        var at = reading.At ?? time.Now;
        return new SensorReading(id, reading.Value.ToString(), reading.Value, "°C", SensorStatus.Ok, at, at);
    }
}

/// <summary>Switches with states the test sets; records what it was told to do.</summary>
public sealed class FakeSwitchController : ISwitchController
{
    public Dictionary<string, SwitchState> States { get; } = [];

    public List<(string EntityId, bool On)> Sets { get; } = [];

    public Task<IReadOnlyDictionary<string, SwitchState>> GetStatesAsync(
        IReadOnlyCollection<string> entityIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<string, SwitchState> found = entityIds.Where(States.ContainsKey).ToDictionary(id => id, id => States[id]);
        return Task.FromResult(found);
    }

    public Task<SwitchState> SetAsync(string entityId, bool on, CancellationToken cancellationToken = default)
    {
        Sets.Add((entityId, on));
        States[entityId] = on ? SwitchState.On : SwitchState.Off;
        return Task.FromResult(States[entityId]);
    }
}
