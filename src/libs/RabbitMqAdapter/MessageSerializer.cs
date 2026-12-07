using System.Text.Json;
using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <summary>The wire format: JSON (camelCase) with the message type in the AMQP <c>type</c> property.</summary>
internal static class MessageSerializer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static byte[] Serialize<TMessage>(TMessage message) => JsonSerializer.SerializeToUtf8Bytes(message, Json);

    public static TMessage? Deserialize<TMessage>(ReadOnlyMemory<byte> body) => JsonSerializer.Deserialize<TMessage>(body.Span, Json);

    public static BasicProperties CreateProperties<TMessage>() => new()
    {
        ContentType = "application/json",
        DeliveryMode = DeliveryModes.Persistent,
        MessageId = Guid.NewGuid().ToString(),
        Type = typeof(TMessage).FullName,
        Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
    };
}
