using System.Net;
using System.Text;
using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantSwitchControllerTests
{
    private readonly Dictionary<string, string> _states = new()
    {
        ["switch.centrala"] = "off",
        ["switch.plug"] = "on",
        ["switch.offline"] = "unavailable",
        ["sensor.kitchen_temperature"] = "21.5",
    };

    private readonly List<(string Path, string? Body)> _calls = [];

    [Fact]
    public async Task GetStatesAsync_reads_each_asked_switch_and_leaves_unknown_ones_out()
    {
        var (controller, handler) = Create();

        var states = await controller.GetStatesAsync(["switch.centrala", "switch.plug", "switch.offline", "switch.gone"]);

        Assert.Equal(SwitchState.Off, states["switch.centrala"]);
        Assert.Equal(SwitchState.On, states["switch.plug"]);
        Assert.Equal(SwitchState.Unavailable, states["switch.offline"]);
        Assert.False(states.ContainsKey("switch.gone"));
        Assert.Equal(4, handler.Requests.Count);
        Assert.All(handler.Requests, r => Assert.StartsWith("/api/states/switch.", r.RequestUri!.AbsolutePath, StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetStatesAsync_with_no_switches_sends_nothing()
    {
        var (controller, handler) = Create();

        Assert.Empty(await controller.GetStatesAsync([]));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData(true, "turn_on", SwitchState.On)]
    [InlineData(false, "turn_off", SwitchState.Off)]
    public async Task SetAsync_calls_the_switch_service_and_returns_the_new_state(bool on, string service, SwitchState expected)
    {
        var (controller, _) = Create();

        var state = await controller.SetAsync("switch.centrala", on);

        Assert.Equal(expected, state);
        var call = Assert.Single(_calls, c => c.Path.StartsWith("/api/services/", StringComparison.Ordinal));
        Assert.Equal($"/api/services/switch/{service}", call.Path);
        Assert.Equal("""{"entity_id":"switch.centrala"}""", call.Body);
    }

    [Fact]
    public async Task SetAsync_of_a_switch_home_assistant_does_not_know_is_not_found_and_calls_no_service()
    {
        var (controller, _) = Create();

        var ex = await Assert.ThrowsAsync<SensorReadException>(() => controller.SetAsync("switch.gone", true));

        Assert.Equal(SensorReadFailure.NotFound, ex.Failure);
        Assert.DoesNotContain(_calls, c => c.Path.StartsWith("/api/services/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SetAsync_refuses_an_entity_that_is_not_a_switch()
    {
        var (controller, handler) = Create();

        await Assert.ThrowsAsync<ArgumentException>(() => controller.SetAsync("light.kitchen", true));
        Assert.Empty(handler.Requests);
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string StateJson(string entityId, string state) =>
        $$"""{"entity_id":"{{entityId}}","state":"{{state}}","attributes":{},"last_changed":"2026-12-08T09:00:00+00:00","last_updated":"2026-12-08T09:00:00+00:00"}""";

    /// <summary>A fake Home Assistant: states from <see cref="_states"/>; a switch service flips the state and reports it.</summary>
    private (ISwitchController Controller, FakeHttpMessageHandler Handler) Create()
    {
        var handler = new FakeHttpMessageHandler(async (request, ct) =>
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            _calls.Add((path, body));

            if (path == "/api/states")
            {
                return Json($"[{string.Join(',', _states.Select(s => StateJson(s.Key, s.Value)))}]");
            }

            if (path.StartsWith("/api/states/", StringComparison.Ordinal))
            {
                var id = path["/api/states/".Length..];
                return _states.TryGetValue(id, out var state) ? Json(StateJson(id, state)) : new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            var entityId = "switch.centrala";
            _states[entityId] = path.EndsWith("turn_on", StringComparison.Ordinal) ? "on" : "off";
            return Json($"[{StateJson(entityId, _states[entityId])}]");
        });

        var options = new HomeAssistantOptions { BaseUrl = new Uri("https://ha.example.test"), Token = "test-token" };
        var http = new HttpClient(handler);
        ServiceCollectionExtensions.ConfigureHttpClient(http, options);
        return (new HomeAssistantSwitchController(new HomeAssistantClient(http)), handler);
    }
}
