using System.Net;
using System.Text;
using System.Text.Json;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.WebSockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantSensorStreamTests : IAsyncLifetime
{
    private const string KitchenEntity = "sensor.kitchen_temperature";
    private const string OfficeEntity = "sensor.office_temperature";

    // T0900 and T0901 in the JSON templates: 2026-12-10T09:00:00Z and a minute later, in Unix seconds.
    private static readonly DateTimeOffset At0900 = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset At0901 = At0900.AddMinutes(1);

    private readonly FakeHomeAssistantWebSocket _server = new();
    private readonly FakeTimeProvider _time = new(At0900);
    private readonly SensorPlausibilityOptions _plausibility = new() { Enabled = false, ReReadDelaySeconds = 0 };
    private HomeAssistantWebSocketClient _webSocket = null!;

    public Task InitializeAsync()
    {
        _server.Results["subscribe_entities"] = "null";
        _webSocket = new HomeAssistantWebSocketClient(_server, Microsoft.Extensions.Options.Options.Create(Options()), NullLogger<HomeAssistantWebSocketClient>.Instance);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _webSocket.DisposeAsync();

    [Fact]
    public async Task Subscribes_to_the_sensors_entities_only()
    {
        await using var readings = Watch("kitchen", "office", "kitchen");
        var next = readings.MoveNextAsync();
        var id = await WaitForSubscription();
        Push(id, """{"a":{"KITCHEN":{"s":"21.5","a":{},"c":"x","lc":T0900}}}""");
        Assert.True(await next);

        var command = Assert.Single(_server.Current.Commands);
        Assert.Equal("subscribe_entities", (string)command["type"]!);
        Assert.Equal([KitchenEntity, OfficeEntity], command["entity_ids"]!.AsArray().Select(e => (string)e!).Order());
    }

    [Fact]
    public async Task Streams_the_current_state_then_each_change()
    {
        await using var readings = Watch("kitchen", "office");
        var next = readings.MoveNextAsync();
        var id = await WaitForSubscription();

        Push(id, """
            {"a":{
              "KITCHEN":{"s":"21.5","a":{"unit_of_measurement":"°C"},"c":"x","lc":T0900},
              "OFFICE":{"s":"unavailable","a":{},"c":"y","lc":T0900}}}
            """);
        Assert.True(await next);
        var first = readings.Current;
        Assert.True(await readings.MoveNextAsync());
        var both = new[] { first, readings.Current };
        var kitchen = both.Single(r => r.Id == "kitchen");
        Assert.Equal(21.5, kitchen.NumericValue);
        Assert.Equal("°C", kitchen.Unit);
        Assert.Equal(At0900, kitchen.LastUpdated);
        Assert.Equal(SensorStatus.Unavailable, both.Single(r => r.Id == "office").Status);

        Push(id, """{"c":{"KITCHEN":{"+":{"s":"22.0","c":"z","lc":T0901}}}}""");
        Assert.True(await readings.MoveNextAsync());
        Assert.Equal("kitchen", readings.Current.Id.Value);
        Assert.Equal(22.0, readings.Current.NumericValue);
        Assert.Equal("°C", readings.Current.Unit);
        Assert.Equal(At0901, readings.Current.LastChanged);
    }

    [Fact]
    public async Task Readings_are_checked_for_plausibility()
    {
        _plausibility.Enabled = true;
        await using var readings = Watch("kitchen");
        var next = readings.MoveNextAsync();
        var id = await WaitForSubscription();

        Push(id, """{"a":{"KITCHEN":{"s":"21.5","a":{},"c":"x","lc":T0900}}}""");
        Assert.True(await next);
        Assert.Equal(21.5, readings.Current.NumericValue);

        // A glitch to 0 that Home Assistant still reports when asked again: the last good value stands in.
        Push(id, """{"c":{"KITCHEN":{"+":{"s":"0","c":"z","lc":T0901}}}}""");
        Assert.True(await readings.MoveNextAsync());
        Assert.Equal(21.5, readings.Current.NumericValue);
        Assert.True(readings.Current.Estimated);
    }

    [Fact]
    public async Task A_dropped_connection_ends_the_stream_as_transient()
    {
        await using var readings = Watch("kitchen");
        var next = readings.MoveNextAsync();
        await WaitForSubscription();

        _server.Current.Close();

        var ex = await Assert.ThrowsAsync<SensorReadException>(async () => await next);
        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
    }

    [Fact]
    public void Changes_keep_the_fields_they_do_not_carry()
    {
        var states = new EntityStates();
        states.Apply(Json("""{"a":{"e":{"s":"1","a":{"unit_of_measurement":"°C","x":1},"lc":T0900}}}"""));

        var changed = Assert.Single(states.Apply(Json("""{"c":{"e":{"+":{"lu":T0901,"a":{"x":2}},"-":{"a":["unit_of_measurement"]}}}}""")));

        Assert.Equal("1", changed.State);
        Assert.Equal(At0900, changed.LastChanged);
        Assert.Equal(At0901, changed.LastUpdated);
        Assert.Equal(2, changed.Attributes!["x"].GetInt32());
        Assert.False(changed.Attributes.ContainsKey("unit_of_measurement"));
    }

    [Fact]
    public void Changes_to_unknown_or_removed_entities_are_ignored()
    {
        var states = new EntityStates();
        states.Apply(Json("""{"a":{"e":{"s":"1","lc":T0900}}}"""));
        states.Apply(Json("""{"r":["e"]}"""));

        Assert.Empty(states.Apply(Json("""{"c":{"e":{"+":{"s":"2"}},"other":{"+":{"s":"3"}}}}""")));
    }

    /// <summary>Fills in the placeholders of a JSON template: entity ids and Unix times.</summary>
    private static string Fill(string template) => template
        .Replace("KITCHEN", KitchenEntity, StringComparison.Ordinal)
        .Replace("OFFICE", OfficeEntity, StringComparison.Ordinal)
        .Replace("T0900", At0900.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
        .Replace("T0901", At0901.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private static JsonElement Json(string template) => JsonDocument.Parse(Fill(template)).RootElement.Clone();

    private static HomeAssistantOptions Options() => new()
    {
        BaseUrl = new Uri("https://ha.example.test"),
        Token = "test-token",
        Sensors = new(StringComparer.OrdinalIgnoreCase) { ["kitchen"] = KitchenEntity, ["office"] = OfficeEntity },
    };

    private static HttpResponseMessage Answer(HttpRequestMessage request)
    {
        // Home Assistant asked again still reports the glitch; there is no history.
        var body = request.RequestUri!.AbsolutePath.StartsWith("/api/states/", StringComparison.Ordinal)
            ? Fill("""{"entity_id":"KITCHEN","state":"0","attributes":{},"last_changed":"2026-12-10T09:01:00Z","last_updated":"2026-12-10T09:01:00Z"}""")
            : "[]";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private IAsyncEnumerator<SensorReading> Watch(params string[] ids)
    {
        var options = Options();
        var http = new HttpClient(new FakeHttpMessageHandler((request, _) => Task.FromResult(Answer(request))));
        ServiceCollectionExtensions.ConfigureHttpClient(http, options);
        var reader = new HomeAssistantSensorReader(new HomeAssistantClient(http), new StaticOptionsMonitor(options), []);
        var plausible = new PlausibleSensorReader(
            reader,
            new SensorPlausibility(),
            new PlausibilityMonitor(_plausibility),
            _time,
            NullLogger<PlausibleSensorReader>.Instance);

        return new HomeAssistantSensorStream(_webSocket, reader, plausible)
            .WatchAsync(ids.Select(id => new SensorId(id)).ToList())
            .GetAsyncEnumerator();
    }

    private async Task<int> WaitForSubscription()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (_server.Connections.Count == 0 || _server.Current.Commands.IsEmpty)
        {
            await Task.Delay(10, timeout.Token);
        }

        return (int)_server.Current.Commands.First()["id"]!;
    }

    private void Push(int id, string compressedEvent) =>
        _server.Current.Push("{\"id\":" + id + ",\"type\":\"event\",\"event\":" + Fill(compressedEvent) + "}");

    private sealed class PlausibilityMonitor(SensorPlausibilityOptions value) : IOptionsMonitor<SensorPlausibilityOptions>
    {
        public SensorPlausibilityOptions CurrentValue => value;

        public SensorPlausibilityOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<SensorPlausibilityOptions, string?> listener) => null;
    }
}
