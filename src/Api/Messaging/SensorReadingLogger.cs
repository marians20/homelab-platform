using Messaging.Sensors;
using RabbitMqAdapter;

namespace Api.Messaging;

/// <summary>Logs every sensor reading the Worker publishes.</summary>
public sealed class SensorReadingLogger(ILogger<SensorReadingLogger> logger) : IMessageHandler<SensorReadingMessage>
{
    public Task HandleAsync(SensorReadingMessage message, MessageContext context, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Sensor {SensorId} = {Value} {Unit} ({Status})",
            message.SensorId,
            message.RawValue,
            message.Unit,
            message.Status);
        return Task.CompletedTask;
    }
}
