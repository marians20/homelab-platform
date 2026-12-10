using Api.Caching;
using Api.Hubs;
using Api.Mappers;
using Messaging.Sensors;
using Microsoft.AspNetCore.SignalR;
using RabbitMqAdapter;

namespace Api.Messaging;

/// <summary>
/// Keeps every sensor reading the Worker publishes in <see cref="SensorReadingCache"/>, and pushes it to the browsers
/// connected to <see cref="SensorsHub"/>.
/// </summary>
public sealed class SensorReadingBroadcaster(
    IHubContext<SensorsHub> hub,
    SensorReadingCache cache,
    ILogger<SensorReadingBroadcaster> logger) : IMessageHandler<SensorReadingMessage>
{
    public async Task HandleAsync(SensorReadingMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        logger.SensorReadingReceived(message.SensorId, message.RawValue, message.Unit, message.Status);

        await cache.SetAsync(message, cancellationToken);
        await hub.Clients.All.SendAsync(SensorsHub.ReadingEvent, message.ToUpdate(), cancellationToken);
    }
}
