using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Heating;
using Persistence.Entities;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class HeatingControllersTests
{
    private readonly ApiFactory _factory;

    public HeatingControllersTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.HeatingZones.Zones.Clear();
        _factory.HeatingZones.Created.Clear();
        _factory.HeatingHolidays.Holidays.Clear();
        _factory.HeatingSetup.Levels.Clear();
        _factory.HeatingSetup.Targets.Clear();
        _factory.HeatingZones.Zones.Add(new ZoneInfo(1, "Living Room", 16m, ["living-room-temperature"], new Dictionary<HeatingLevel, decimal>(), [], null, ["valve-living-room"]));
    }

    [Fact]
    public async Task A_zone_is_created_with_the_default_minimum_and_a_location()
    {
        using var response = await _factory.CreateClient().PostAsJsonAsync("/api/v1/heating/zones", new { name = "Office" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.EndsWith("/api/v1/heating/zones/2", response.Headers.Location?.ToString());
        Assert.Equal(16m, Assert.Single(_factory.HeatingZones.Created).MinimumTemperature);
    }

    [Fact]
    public async Task A_zone_without_a_name_or_with_a_silly_minimum_is_a_bad_request()
    {
        var client = _factory.CreateClient();

        using var noName = await client.PostAsJsonAsync("/api/v1/heating/zones", new { name = string.Empty });
        using var tooHot = await client.PostAsJsonAsync("/api/v1/heating/zones", new { name = "Sauna", minimumTemperature = 60 });

        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooHot.StatusCode);
        Assert.Empty(_factory.HeatingZones.Created);
    }

    [Fact]
    public async Task A_change_the_heating_refuses_is_a_bad_request_that_says_why()
    {
        using var response = await _factory.CreateClient().PostAsJsonAsync("/api/v1/heating/zones", new { name = "Taken" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("There is already a zone named 'Taken'.", json.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task An_unknown_zone_or_holiday_is_not_found()
    {
        var client = _factory.CreateClient();

        using var zone = await client.GetAsync("/api/v1/heating/zones/404");
        using var holiday = await client.DeleteAsync("/api/v1/heating/holidays/404");

        Assert.Equal(HttpStatusCode.NotFound, zone.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, holiday.StatusCode);
        using var json = JsonDocument.Parse(await zone.Content.ReadAsStringAsync());
        Assert.Equal("There is no heating zone 404.", json.RootElement.GetProperty("detail").GetString());
        Assert.Equal("HEAT-0001", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_program_is_sent_and_returned_with_day_and_level_names()
    {
        const string program = """[{ "days": ["Monday", "Friday"], "time": "06:30", "level": "Comfort", "lead": true }]""";
        using var body = new StringContent(program, Encoding.UTF8, "application/json");

        using var response = await _factory.CreateClient().PutAsync("/api/v1/heating/zones/1/program", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var point = Assert.Single(_factory.HeatingZones.Zones[0].Program);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], point.Days);
        Assert.Equal(new TimeOnly(6, 30), point.Time);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var returned = json.RootElement.GetProperty("program")[0];
        Assert.Equal("Monday", returned.GetProperty("days")[0].GetString());
        Assert.Equal("06:30:00", returned.GetProperty("time").GetString());
        Assert.Equal("Comfort", returned.GetProperty("level").GetString());
    }

    [Fact]
    public async Task A_hold_outside_5_to_30_degrees_is_a_bad_request()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync(
            "/api/v1/heating/zones/1/hold",
            new { temperature = 50, until = FakeActuatorCatalog.Seen.AddHours(1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(_factory.HeatingZones.Zones[0].Override);
    }

    [Fact]
    public async Task Levels_are_keyed_by_name()
    {
        using var response = await _factory.CreateClient().PutAsJsonAsync("/api/v1/heating/levels", new { Comfort = 21.5 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(21.5m, _factory.HeatingSetup.Levels[HeatingLevel.Comfort]);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(21.5m, json.RootElement.GetProperty("Comfort").GetDecimal());
    }

    [Fact]
    public async Task Targets_say_what_decided_them()
    {
        _factory.HeatingSetup.Targets.Add(new ZoneTargetInfo(
            1,
            "Living Room",
            16m,
            new ZoneTarget(21m, HeatingLevel.Comfort, TargetSource.Program, Lead: true, FakeActuatorCatalog.Seen)));

        using var response = await _factory.CreateClient().GetAsync("/api/v1/heating/targets");

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var target = json.RootElement[0].GetProperty("target");
        Assert.Equal("Program", target.GetProperty("source").GetString());
        Assert.Equal("Comfort", target.GetProperty("level").GetString());
        Assert.True(target.GetProperty("lead").GetBoolean());
    }

    [Fact]
    public async Task Status_says_what_the_controller_decided_and_why()
    {
        _factory.HeatingSetup.Status = new HeatingStatusInfo(
            true,
            true,
            "On: Office is 15.8 °C, below its minimum 16.0 °C",
            FakeActuatorCatalog.Seen,
            FakeActuatorCatalog.Seen,
            [new ZoneStatusInfo(3, "Office", 15.8m, 16m, 18m, TargetSource.Program, HeatingLevel.Eco, false, false, true, FakeActuatorCatalog.Seen, true)]);

        using var response = await _factory.CreateClient().GetAsync("/api/v1/heating/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("boilerOn").GetBoolean());
        Assert.Equal("On: Office is 15.8 °C, below its minimum 16.0 °C", json.RootElement.GetProperty("reason").GetString());
        var office = json.RootElement.GetProperty("zones")[0];
        Assert.Equal(15.8m, office.GetProperty("temperature").GetDecimal());
        Assert.True(office.GetProperty("guardDemand").GetBoolean());
        Assert.Equal("Program", office.GetProperty("source").GetString());
    }
}
