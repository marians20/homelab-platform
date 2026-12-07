namespace Messaging.Sensors.Tests;

public sealed class SensorTopicsTests
{
    [Fact]
    public void Routing_keys_put_the_message_type_first()
    {
        Assert.Equal("reading.living-room.temperature", SensorTopics.Reading("living-room.temperature"));
        Assert.Equal("status.living-room.temperature", SensorTopics.StatusChanged("living-room.temperature"));
    }

    [Fact]
    public void Subscriptions_select_one_message_type_on_the_sensors_exchange()
    {
        Assert.Equal(new("sensors", "api.sensor-readings", "reading.#"), SensorTopics.Readings("api.sensor-readings"));
        Assert.Equal(new("sensors", "api.sensor-status", "status.#"), SensorTopics.StatusChanges("api.sensor-status"));
    }

    [Fact]
    public void Subscription_can_select_one_sensor()
    {
        Assert.Equal("reading.front-door", SensorTopics.Readings("q", "front-door").RoutingKey);
        Assert.Equal("status.front-door", SensorTopics.StatusChanges("q", "front-door").RoutingKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Blank_sensor_id_is_rejected(string sensorId)
    {
        Assert.Throws<ArgumentException>(() => SensorTopics.Reading(sensorId));
    }
}
