using Api.Caching;
using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

public sealed class CachedSensorReaderTests
{
    private static readonly DateTimeOffset Changed = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly CountingSensorReader inner = new();
    private readonly SensorReadingCache cache;
    private readonly CachedSensorReader reader;

    public CachedSensorReaderTests()
    {
        var hybrid = new ServiceCollection().AddHybridCache().Services.BuildServiceProvider().GetRequiredService<HybridCache>();
        cache = new SensorReadingCache(hybrid);
        reader = new CachedSensorReader(inner, cache);
    }

    [Fact]
    public async Task A_reading_from_the_worker_is_served_without_asking_home_assistant()
    {
        await cache.SetAsync(new SensorReadingMessage("kitchen", "21.5", 21.5, "°C", SensorState.Ok, Changed, Changed, Estimated: true));

        var readings = await reader.GetManyAsync(["kitchen"]);

        var reading = Assert.Single(readings);
        Assert.Equal(new SensorReading("kitchen", "21.5", 21.5, "°C", SensorStatus.Ok, Changed, Changed, Estimated: true), reading);
        Assert.Empty(inner.Requests);
    }

    [Fact]
    public async Task Only_the_missing_sensors_are_read_in_one_batch_and_then_cached()
    {
        await cache.SetAsync(new SensorReadingMessage("kitchen", "21.5", 21.5, "°C", SensorState.Ok, Changed, Changed));

        var first = await reader.GetManyAsync(["kitchen", "office", "bedroom", "office"]);
        var second = await reader.GetManyAsync(["office", "bedroom"]);

        Assert.Equal(["bedroom", "kitchen", "office"], first.Select(r => r.Id.Value).Order());
        var request = Assert.Single(inner.Requests);
        Assert.Equal(["office", "bedroom"], request.Select(id => id.Value));
        Assert.Equal(2, second.Count);
    }

    [Fact]
    public async Task A_single_reading_goes_through_the_cache_too()
    {
        var first = await reader.GetAsync("office");
        var second = await reader.GetAsync("office");

        Assert.Equal(first, second);
        Assert.Single(inner.Requests);
    }

    private sealed class CountingSensorReader : ISensorReader
    {
        public List<IReadOnlyList<SensorId>> Requests { get; } = [];

        public Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SensorReading>> GetManyAsync(IEnumerable<SensorId> ids, CancellationToken cancellationToken = default)
        {
            var requested = ids.ToList();
            Requests.Add(requested);
            return Task.FromResult<IReadOnlyList<SensorReading>>(requested
                .Select(id => new SensorReading(id, "20", 20, "°C", SensorStatus.Ok, Changed, Changed))
                .ToList());
        }

        public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
            SensorId id,
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
