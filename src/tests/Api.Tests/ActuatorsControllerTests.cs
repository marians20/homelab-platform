using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Actuators;
using HomeAssistantBridge.Abstractions;
using Persistence.Entities;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class ActuatorsControllerTests
{
    private readonly ApiFactory _factory;

    public ActuatorsControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Actuators.Items.Clear();
        _factory.Actuators.Switched.Clear();
        _factory.Actuators.Items.Add(new ActuatorInfo(
            "centrala",
            "switch.centrala",
            "Centrala",
            "Kitchen",
            null,
            false,
            FakeActuatorCatalog.Seen,
            FakeActuatorCatalog.Seen,
            SwitchState.Off));
    }

    [Fact]
    public async Task List_returns_the_actuators_with_their_states()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/v1/actuators");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var centrala = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Equal("centrala", centrala.GetProperty("id").GetString());
        Assert.Equal("Off", centrala.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, centrala.GetProperty("kind").ValueKind);
    }

    [Fact]
    public async Task SetKind_marks_the_boiler_by_name()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync("/api/v1/actuators/centrala/kind", new { kind = "Boiler" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ActuatorKind.Boiler, Assert.Single(_factory.Actuators.Items).Kind);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Boiler", json.RootElement.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task SetKind_rejects_an_unknown_kind()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync("/api/v1/actuators/centrala/kind", new { kind = "Toaster" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(Assert.Single(_factory.Actuators.Items).Kind);
    }

    [Fact]
    public async Task SetState_turns_the_actuator_on()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync("/api/v1/actuators/centrala/state", new { on = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("centrala", true), Assert.Single(_factory.Actuators.Switched));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("On", json.RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public async Task SetState_without_on_is_a_bad_request_and_switches_nothing()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync("/api/v1/actuators/centrala/state", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.Actuators.Switched);
    }

    [Fact]
    public async Task An_unknown_actuator_is_not_found()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync("/api/v1/actuators/attic/state", new { on = true });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ACT-0001", json.RootElement.GetProperty("code").GetString());
    }
}
