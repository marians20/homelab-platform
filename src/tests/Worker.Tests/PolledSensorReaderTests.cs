using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Worker.Sensors;

namespace Worker.Tests;

public sealed class PolledSensorReaderTests
{
    private static readonly DateTimeOffset Changed = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Changed);
    private readonly CountingSensorReader _homeAssistant = new();
    private readonly LatestSensorReadings _latest;
    private readonly PolledSensorReader _reader;

    public PolledSensorReaderTests()
    {
        _latest = new LatestSensorReadings(_time);
        _reader = new PolledSensorReader(
            _homeAssistant,
            _latest,
            Options.Create(new SensorPollingOptions { IntervalSeconds = 30 }));
    }

    [Fact]
    public async Task The_pollers_readings_are_served_without_asking_home_assistant()
    {
        var polled = Reading("kitchen", 21.5);
        _latest.Remember([polled]);

        var readings = await _reader.GetManyAsync(["kitchen"]);

        Assert.Equal(polled, Assert.Single(readings));
        Assert.Empty(_homeAssistant.Requests);
    }

    [Fact]
    public async Task Sensors_the_poller_did_not_read_are_read_in_one_batch()
    {
        _latest.Remember([Reading("kitchen", 21.5)]);

        var readings = await _reader.GetManyAsync(["kitchen", "office", "bedroom", "office"]);

        Assert.Equal(["bedroom", "kitchen", "office"], readings.Select(r => r.Id.Value).Order());
        Assert.Equal(["office", "bedroom"], Assert.Single(_homeAssistant.Requests).Select(id => id.Value));
    }

    [Fact]
    public async Task A_reading_older_than_two_poll_intervals_is_read_again()
    {
        _latest.Remember([Reading("kitchen", 21.5)]);

        _time.Advance(TimeSpan.FromSeconds(60));
        await _reader.GetManyAsync(["kitchen"]);
        Assert.Empty(_homeAssistant.Requests);

        _time.Advance(TimeSpan.FromSeconds(1));
        var reading = Assert.Single(await _reader.GetManyAsync(["kitchen"]));
        Assert.Equal(20, reading.NumericValue);
        Assert.Single(_homeAssistant.Requests);
    }

    [Fact]
    public void The_poller_gets_home_assistant_and_everyone_else_the_polled_readings()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISensorReader, CountingSensorReader>();
        services.AddOptions<SensorPollingOptions>();
        services.AddPolledSensorReadings();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.IsType<PolledSensorReader>(provider.GetRequiredService<ISensorReader>());
        Assert.IsType<CountingSensorReader>(provider.GetRequiredKeyedService<ISensorReader>(PolledSensorReader.HomeAssistantKey));
    }

    private static SensorReading Reading(string id, double value) =>
        new(id, value.ToString(System.Globalization.CultureInfo.InvariantCulture), value, "°C", SensorStatus.Ok, Changed, Changed);

    private sealed class CountingSensorReader : ISensorReader
    {
        public List<IReadOnlyList<SensorId>> Requests { get; } = [];

        public Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SensorReading>> GetManyAsync(IEnumerable<SensorId> ids, CancellationToken cancellationToken = default)
        {
            var requested = ids.ToList();
            Requests.Add(requested);
            return Task.FromResult<IReadOnlyList<SensorReading>>(requested.Select(id => Reading(id.Value, 20)).ToList());
        }

        public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
            SensorId id,
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
