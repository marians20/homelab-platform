using System.Text.Json;

namespace Messaging.Sensors.Tests;

/// <summary>The JSON other services read. Serialized the way the adapter does it (web defaults).</summary>
public sealed class WireFormatTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Reading_is_camel_case_with_the_status_as_a_string()
    {
        var json = JsonSerializer.Serialize(new SensorReadingMessage("kitchen.temperature", "21.5", 21.5, "°C", SensorState.Unavailable, Now, Now), Json);

        Assert.Contains("\"sensorId\":\"kitchen.temperature\"", json, StringComparison.Ordinal);
        Assert.Contains("\"numericValue\":21.5", json, StringComparison.Ordinal);
        Assert.Contains("\"status\":\"Unavailable\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Reading_from_a_publisher_without_the_estimated_field_is_not_estimated()
    {
        const string json = """
            {"sensorId":"kitchen.temperature","rawValue":"21.5","numericValue":21.5,"unit":"°C","status":"Ok","lastChanged":"2026-12-08T10:00:00+00:00","lastUpdated":"2026-12-08T10:00:00+00:00"}
            """;

        var message = JsonSerializer.Deserialize<SensorReadingMessage>(json, Json)!;

        Assert.False(message.Estimated);
    }

    [Fact]
    public void Status_change_round_trips()
    {
        var message = new SensorStatusChangedMessage("front-door", SensorState.Unknown, SensorState.Ok, Now);

        var json = JsonSerializer.Serialize(message, Json);

        Assert.Contains("\"previousStatus\":\"Unknown\"", json, StringComparison.Ordinal);
        Assert.Equal(message, JsonSerializer.Deserialize<SensorStatusChangedMessage>(json, Json));
    }
}
