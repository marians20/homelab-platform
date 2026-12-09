using HomeAssistantBridge.Abstractions;
using Messaging.Sensors;
using Worker.Mappers;

namespace Worker.Tests;

public sealed class SensorMessageMappersTests
{
    [Fact]
    public void Maps_every_field()
    {
        var changed = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
        var updated = changed.AddMinutes(5);
        var reading = new SensorReading("kitchen.temperature", "21.5", 21.5, "°C", SensorStatus.Ok, changed, updated, Estimated: true);

        var message = reading.ToMessage();

        Assert.Equal(new SensorReadingMessage("kitchen.temperature", "21.5", 21.5, "°C", SensorState.Ok, changed, updated, Estimated: true), message);
    }

    [Theory]
    [InlineData(SensorStatus.Ok, SensorState.Ok)]
    [InlineData(SensorStatus.Unavailable, SensorState.Unavailable)]
    [InlineData(SensorStatus.Unknown, SensorState.Unknown)]
    public void Maps_every_status(SensorStatus status, SensorState expected)
    {
        Assert.Equal(expected, status.ToState());
    }
}
