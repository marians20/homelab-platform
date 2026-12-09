using Messaging.Sensors;
using RabbitMqAdapter;

namespace Api.Messaging;

/// <summary>Logs every sensor status change the Worker publishes.</summary>
public sealed class SensorStatusChangedLogger(ILogger<SensorStatusChangedLogger> logger) : IMessageHandler<SensorStatusChangedMessage>
{
    public Task HandleAsync(SensorStatusChangedMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        logger.SensorStatusChanged(
            message.SensorId,
            message.PreviousStatus,
            message.Status,
            message.ChangedAt);
        return Task.CompletedTask;
    }
}
