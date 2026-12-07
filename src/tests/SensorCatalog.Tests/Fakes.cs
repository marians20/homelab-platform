using HomeAssistantBridge.Abstractions;

namespace SensorCatalog.Tests;

/// <summary>A Home Assistant device list the test sets.</summary>
public sealed class FakeDeviceCatalog : IDeviceCatalog
{
    public List<Device> Devices { get; } = [];

    public Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Device>>(Devices);
}

/// <summary>Reads every sensor as 21.5 °C and records the ids it was asked for.</summary>
public sealed class FakeSensorReader : ISensorReader
{
    public List<IReadOnlyList<SensorId>> Requests { get; } = [];

    public Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Reading(id));

    public Task<IReadOnlyList<SensorReading>> GetManyAsync(IEnumerable<SensorId> ids, CancellationToken cancellationToken = default)
    {
        var list = ids.ToList();
        Requests.Add(list);
        return Task.FromResult<IReadOnlyList<SensorReading>>(list.Select(Reading).ToList());
    }

    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    private static SensorReading Reading(SensorId id) =>
        new(id, "21.5", 21.5, "°C", SensorStatus.Ok, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
}

/// <summary>A clock the test moves by hand.</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}
