using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Heating;
using Persistence.Entities;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class SettingsTransferControllerTests
{
    private readonly ApiFactory _factory;

    public SettingsTransferControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.SettingsTransfer.Imported.Clear();
        _factory.SettingsTransfer.Exported = new SettingsFile(
            SettingsFile.CurrentVersion,
            new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero),
            new HeatingSettingsInfo(false, "centrala", "Europe/Bucharest", 5m, 0.3m, 0.2m, 5, 5, 0.5m, 1.5m, 240, 240),
            new Dictionary<HeatingLevel, decimal> { [HeatingLevel.Comfort] = 21m },
            [
                new ZoneSettings(
                    "Living Room",
                    16m,
                    ["living-room-temperature"],
                    new Dictionary<HeatingLevel, decimal>(),
                    [new SwitchPointInfo([DayOfWeek.Monday], new TimeOnly(6, 30), HeatingLevel.Comfort, true)]),
            ],
            [new HolidaySettings("Ski trip", new DateTimeOffset(2027, 1, 10, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 1, 17, 0, 0, 0, TimeSpan.Zero), HeatingLevel.Frost, 0, null)],
            [new SensorSettings("living-room-temperature", "Living Room Temperature", true)],
            [new ActuatorSettings("centrala", "Centrala", ActuatorKind.Boiler)]);
    }

    [Fact]
    public async Task The_export_is_readable_json_that_imports_back_as_it_was()
    {
        var client = _factory.CreateClient();

        var json = await client.GetStringAsync("/api/v1/settings/export");
        using var import = await client.PostAsync("/api/v1/settings/import", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        var root = JsonNode.Parse(json)!;
        Assert.Equal(1, root["version"]!.GetValue<int>());
        Assert.Equal("Comfort", root["zones"]![0]!["program"]![0]!["level"]!.GetValue<string>());
        Assert.Equal("Monday", root["zones"]![0]!["program"]![0]!["days"]![0]!.GetValue<string>());
        Assert.Equal("06:30:00", root["zones"]![0]!["program"]![0]!["time"]!.GetValue<string>());
        Assert.Equal("Boiler", root["actuators"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, import.StatusCode);
        Assert.Equivalent(_factory.SettingsTransfer.Exported, Assert.Single(_factory.SettingsTransfer.Imported), strict: true);
        var result = await import.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, result.GetProperty("zones").GetInt32());
        Assert.Equal("The sensor 'attic' is not here: it was skipped.", result.GetProperty("warnings")[0].GetString());
    }

    [Theory]
    [InlineData("heating", "turnOnBelow", 9)]
    [InlineData("zone", "minimumTemperature", 60)]
    [InlineData("zone", "name", "")]
    public async Task A_silly_value_anywhere_in_the_file_is_a_bad_request(string where, string property, object value)
    {
        var client = _factory.CreateClient();
        var file = JsonNode.Parse(await client.GetStringAsync("/api/v1/settings/export"))!;
        var target = where == "heating" ? file["heating"]! : file["zones"]![0]!;
        target[property] = JsonValue.Create(value);

        using var response = await client.PostAsJsonAsync("/api/v1/settings/import", file);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_factory.SettingsTransfer.Imported);
    }

    [Fact]
    public async Task A_file_the_import_refuses_is_a_bad_request_that_says_why()
    {
        var client = _factory.CreateClient();
        var file = JsonNode.Parse(await client.GetStringAsync("/api/v1/settings/export"))!;
        file["version"] = 2;

        using var response = await client.PostAsJsonAsync("/api/v1/settings/import", file);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("This is a version 2 file; only version 1 can be imported.", json.RootElement.GetProperty("detail").GetString());
    }
}
