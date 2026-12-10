using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using RabbitMqAdapter;
using SensorCatalog;
using Worker.Sensors;

namespace Worker.Tests;

public sealed class SensorWatcherTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Now);
    private readonly FakeStream _stream = new();
    private readonly FakeCatalog _catalog = new() { Sensors = ["kitchen", "office"] };
    private readonly FakePublisher _messages = new();
    private readonly LatestSensorReadings _latest;
    private readonly SensorWatcher _watcher;

    public SensorWatcherTests()
    {
        _latest = new LatestSensorReadings(_time);
        _watcher = new SensorWatcher(
            _stream,
            _catalog,
            new SensorReadingPublisher(_latest, _messages, NullLogger<SensorReadingPublisher>.Instance),
            _time,
            NullLogger<SensorWatcher>.Instance);
    }

    public Task InitializeAsync() => _watcher.StartAsync(CancellationToken.None);

    public async Task DisposeAsync()
    {
        await _watcher.StopAsync(CancellationToken.None);
        _watcher.Dispose();
    }

    [Fact]
    public async Task Publishes_each_pushed_reading_and_keeps_it_for_the_controller()
    {
        var watch = await _stream.NextWatch();
        Assert.Equal(["kitchen", "office"], watch.Ids.Select(id => id.Value));

        watch.Push(Reading("kitchen", 21.5));
        await WaitUntil(() => _messages.Readings.Count == 1);

        Assert.Equal("kitchen", Assert.Single(_messages.Readings).SensorId);
        Assert.Equal(21.5, _latest.Find("kitchen", TimeSpan.FromMinutes(1))?.NumericValue);
    }

    [Fact]
    public async Task Watches_the_new_list_when_the_catalog_changes()
    {
        await _stream.NextWatch();

        _catalog.Sensors = ["kitchen", "office", "bedroom"];
        _time.Advance(SensorWatcher.ListCheckInterval);

        var watch = await _stream.NextWatch();
        Assert.Equal(["kitchen", "office", "bedroom"], watch.Ids.Select(id => id.Value));
    }

    [Fact]
    public async Task Keeps_watching_the_same_list_while_it_does_not_change()
    {
        await _stream.NextWatch();

        _time.Advance(SensorWatcher.ListCheckInterval);
        await WaitUntil(() => _catalog.Calls >= 2);

        Assert.Equal(1, _stream.Watches);
    }

    [Fact]
    public async Task Watches_again_after_the_connection_dropped()
    {
        var watch = await _stream.NextWatch();

        watch.Drop();
        await Task.Delay(50);
        Assert.Equal(1, _stream.Watches);
        _time.Advance(SensorWatcher.RetryAfterDrop);

        await _stream.NextWatch();
        Assert.Equal(2, _stream.Watches);
    }

    private static SensorReading Reading(string id, double value) =>
        new(id, value.ToString(System.Globalization.CultureInfo.InvariantCulture), value, "°C", SensorStatus.Ok, Now, Now);

    private static async Task WaitUntil(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class Watch(IReadOnlyCollection<SensorId> ids)
    {
        public Channel<SensorReading> Readings { get; } = Channel.CreateUnbounded<SensorReading>();

        public IReadOnlyCollection<SensorId> Ids { get; } = ids;

        public void Push(SensorReading reading) => Readings.Writer.TryWrite(reading);

        public void Drop() => Readings.Writer.TryComplete(
            new SensorReadException(SensorReadFailure.Transient, "TEST", "Home Assistant WebSocket connection closed."));
    }

    private sealed class FakeStream : ISensorReadingStream
    {
        private readonly Channel<Watch> _started = Channel.CreateUnbounded<Watch>();
        private int _watches;

        public int Watches => _watches;

        public async Task<Watch> NextWatch()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return await _started.Reader.ReadAsync(timeout.Token);
        }

        public async IAsyncEnumerable<SensorReading> WatchAsync(
            IReadOnlyCollection<SensorId> ids,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var watch = new Watch(ids);
            Interlocked.Increment(ref _watches);
            _started.Writer.TryWrite(watch);
            await foreach (var reading in watch.Readings.Reader.ReadAllAsync(cancellationToken))
            {
                yield return reading;
            }
        }
    }

    private sealed class FakeCatalog : ISensorCatalog
    {
        private int _calls;
        private volatile IReadOnlyList<SensorId> _sensors = [];

        public IReadOnlyList<SensorId> Sensors
        {
            get => _sensors;
            set => _sensors = value;
        }

        public int Calls => _calls;

        public Task<IReadOnlyList<SensorId>> GetPolledSensorIdsAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            return Task.FromResult(_sensors);
        }

        public Task<DiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<CatalogSensor>> ListAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakePublisher : IMessagePublisher
    {
        private readonly ConcurrentQueue<SensorReadingMessage> _readings = new();

        public IReadOnlyCollection<SensorReadingMessage> Readings => _readings;

        public Task PublishAsync<TMessage>(string exchange, string routingKey, TMessage message, CancellationToken cancellationToken = default)
        {
            if (message is SensorReadingMessage reading)
            {
                _readings.Enqueue(reading);
            }

            return Task.CompletedTask;
        }
    }
}
