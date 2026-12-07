using RabbitMqAdapter;

namespace Messaging.Sensors.Tests;

public sealed class SensorMessagePublisherExtensionsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private readonly RecordingPublisher _publisher = new();

    [Fact]
    public async Task Reading_goes_to_the_sensors_exchange_with_its_routing_key()
    {
        var message = new SensorReadingMessage("kitchen.temperature", "21.5", 21.5, "°C", SensorState.Ok, Now, Now);

        await _publisher.PublishSensorReadingAsync(message);

        Assert.Equal(("sensors", "reading.kitchen.temperature", (object)message), _publisher.Published.Single());
    }

    [Fact]
    public async Task Status_change_goes_to_the_sensors_exchange_with_its_routing_key()
    {
        var message = new SensorStatusChangedMessage("kitchen.temperature", SensorState.Ok, SensorState.Unavailable, Now);

        await _publisher.PublishSensorStatusChangedAsync(message);

        Assert.Equal(("sensors", "status.kitchen.temperature", (object)message), _publisher.Published.Single());
    }

    private sealed class RecordingPublisher : IMessagePublisher
    {
        public List<(string Exchange, string RoutingKey, object Message)> Published { get; } = [];

        public Task PublishAsync<TMessage>(string exchange, string routingKey, TMessage message, CancellationToken cancellationToken = default)
        {
            Published.Add((exchange, routingKey, message!));
            return Task.CompletedTask;
        }
    }
}
