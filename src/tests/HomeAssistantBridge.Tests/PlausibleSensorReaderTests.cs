using System.Net;
using System.Text;
using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace HomeAssistantBridge.Tests;

public sealed class PlausibleSensorReaderTests
{
    private const string EntityId = "sensor.living_room_temperature";
    private static readonly SensorId Room = "room.temp";
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly SensorPlausibilityOptions _settings = new() { ReReadDelaySeconds = 0 };
    private readonly SensorPlausibility _plausibility = new();
    private readonly List<string> _history = [];
    private string _state = "21.0";
    private DateTimeOffset _updated = Start;
    private int _refreshes;

    /// <summary>What a refresh does to the state; nothing by default, like a device that pushes its values.</summary>
    private Action _onRefresh = () => { };

    [Fact]
    public async Task Takes_a_first_reading_as_it_is_when_there_is_no_history()
    {
        _state = "0";

        var reading = await Reader().GetAsync(Room);

        Assert.Equal(0, reading.NumericValue);
        Assert.False(reading.Estimated);
        Assert.Equal(0, _refreshes);
    }

    [Fact]
    public async Task Replaces_a_glitch_right_after_startup_with_the_median_of_the_history()
    {
        _history.AddRange(["20.8", "21.4", "21.1"]);
        _state = "0";

        var reading = await Reader().GetAsync(Room);

        Assert.Equal(21.1, reading.NumericValue);
        Assert.True(reading.Estimated);
    }

    [Fact]
    public async Task Re_reads_a_glitch_and_keeps_the_last_good_value_when_it_persists()
    {
        var reader = Reader();
        await reader.GetAsync(Room);

        Report("0");
        var reading = await reader.GetAsync(Room);

        Assert.Equal(1, _refreshes);
        Assert.Equal(21.0, reading.NumericValue);
        Assert.Equal("21", reading.RawValue);
        Assert.Equal(SensorStatus.Ok, reading.Status);
        Assert.True(reading.Estimated);
    }

    [Fact]
    public async Task Uses_the_re_read_value_when_the_refresh_fixes_it()
    {
        var reader = Reader();
        await reader.GetAsync(Room);
        _onRefresh = () => Report("21.3");

        Report("0");
        var reading = await reader.GetAsync(Room);

        Assert.Equal(21.3, reading.NumericValue);
        Assert.False(reading.Estimated);
    }

    [Fact]
    public async Task Re_reads_the_same_stuck_report_only_once()
    {
        var reader = Reader();
        await reader.GetAsync(Room);
        Report("0");

        await reader.GetManyAsync([Room]);
        await reader.GetManyAsync([Room]);

        Assert.Equal(1, _refreshes);
    }

    [Fact]
    public async Task Treats_the_sensor_as_unavailable_once_the_last_good_value_is_too_old()
    {
        var reader = Reader();
        await reader.GetAsync(Room);
        Report("0");
        await reader.GetAsync(Room);

        _time.Advance(TimeSpan.FromMinutes(_settings.HoldMinutes + 1));
        var reading = await reader.GetAsync(Room);

        Assert.Equal(SensorStatus.Unavailable, reading.Status);
        Assert.Null(reading.NumericValue);
        Assert.False(reading.Estimated);
    }

    [Fact]
    public async Task Accepts_a_real_change_once_a_new_report_agrees_with_it()
    {
        var reader = Reader();
        await reader.GetAsync(Room);

        Report("14.0");
        Assert.True((await reader.GetAsync(Room)).Estimated);

        Report("13.8");
        var reading = await reader.GetAsync(Room);

        Assert.Equal(13.8, reading.NumericValue);
        Assert.False(reading.Estimated);
    }

    [Fact]
    public async Task Takes_a_reading_close_to_the_last_good_one()
    {
        var reader = Reader();
        await reader.GetAsync(Room);

        Report("23.5");
        var reading = await reader.GetAsync(Room);

        Assert.Equal(23.5, reading.NumericValue);
        Assert.Equal(0, _refreshes);
    }

    [Fact]
    public async Task Passes_unavailable_readings_through()
    {
        var reader = Reader();
        await reader.GetAsync(Room);

        Report("unavailable");
        var reading = await reader.GetAsync(Room);

        Assert.Equal(SensorStatus.Unavailable, reading.Status);
        Assert.Equal(0, _refreshes);
    }

    [Fact]
    public async Task Passes_readings_through_when_disabled()
    {
        _settings.Enabled = false;
        var reader = Reader();
        await reader.GetAsync(Room);

        Report("0");
        var reading = await reader.GetAsync(Room);

        Assert.Equal(0, reading.NumericValue);
        Assert.Equal(0, _refreshes);
    }

    /// <summary>A new report from the device: a new state with a new <c>last_updated</c>.</summary>
    private void Report(string state)
    {
        _updated = _updated.AddMinutes(1);
        _state = state;
    }

    private PlausibleSensorReader Reader()
    {
        var options = new HomeAssistantOptions
        {
            BaseUrl = new Uri("https://ha.example.test"),
            Token = "test-token",
            Sensors = new(StringComparer.OrdinalIgnoreCase) { [Room.Value] = EntityId },
        };
        var http = new HttpClient(new FakeHttpMessageHandler((request, _) => Task.FromResult(Answer(request))));
        ServiceCollectionExtensions.ConfigureHttpClient(http, options);
        var inner = new HomeAssistantSensorReader(new HomeAssistantClient(http), new StaticOptionsMonitor(options), []);

        return new PlausibleSensorReader(
            inner,
            _plausibility,
            new SettingsMonitor(_settings),
            _time,
            NullLogger<PlausibleSensorReader>.Instance);
    }

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;
        string body;
        if (path == "/api/services/homeassistant/update_entity")
        {
            _refreshes++;
            _onRefresh();
            body = "[]";
        }
        else if (path.StartsWith("/api/history/period/", StringComparison.Ordinal))
        {
            var points = _history.Select((state, i) => $$"""{"state":"{{state}}","last_changed":"{{Start.AddHours(-3 + i):O}}"}""");
            body = $"[[{string.Join(',', points)}]]";
        }
        else
        {
            body = $$"""
                {"entity_id":"{{EntityId}}","state":"{{_state}}","attributes":{},"last_changed":"{{_updated:O}}","last_updated":"{{_updated:O}}"}
                """;
        }

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private sealed class SettingsMonitor(SensorPlausibilityOptions value) : IOptionsMonitor<SensorPlausibilityOptions>
    {
        public SensorPlausibilityOptions CurrentValue => value;

        public SensorPlausibilityOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<SensorPlausibilityOptions, string?> listener) => null;
    }
}
