using Api.Hubs;
using Api.Mappers;
using Messaging.Sensors;
using Microsoft.AspNetCore.SignalR;
using RabbitMqAdapter;

namespace Api.Messaging;

/// <summary>Pushes every sensor reading the Worker publishes to the browsers connected to <see cref="SensorsHub"/>.</summary>
public sealed class SensorReadingBroadcaster(
    IHubContext<SensorsHub> hub,
    ILogger<SensorReadingBroadcaster> logger) : IMessageHandler<SensorReadingMessage>
{
    public async Task HandleAsync(SensorReadingMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        logger.LogDebug(
            "Sensor {SensorId} = {Value} {Unit} ({Status})",
            message.SensorId,
            message.RawValue,
            message.Unit,
            message.Status);

        await hub.Clients.All.SendAsync(SensorsHub.ReadingEvent, message.ToUpdate(), cancellationToken);
    }
}
