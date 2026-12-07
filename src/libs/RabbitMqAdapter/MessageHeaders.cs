using System.Text;
using RabbitMQ.Client;

namespace RabbitMqAdapter;

/// <summary>
/// Optional headers of the wire format. A message republished for a retry carries its attempt number and the
/// routing key it was first published with, since the trip back through the retry queue replaces the routing key.
/// </summary>
internal static class MessageHeaders
{
    public const string Attempt = "x-attempt";
    public const string OriginalRoutingKey = "x-original-routing-key";

    /// <summary>Reads the delivery details: attempt 1 and the delivery's own routing key unless the headers say otherwise.</summary>
    public static MessageContext ReadContext(IReadOnlyBasicProperties properties, string routingKey, bool redelivered)
    {
        var headers = properties.Headers;

        var attempt = headers?.TryGetValue(Attempt, out var value) == true && value is int number && number > 0 ? number : 1;
        var originalRoutingKey = headers?.TryGetValue(OriginalRoutingKey, out var key) == true && key is byte[] bytes
            ? Encoding.UTF8.GetString(bytes)
            : routingKey;

        return new MessageContext(properties.MessageId, originalRoutingKey, redelivered, attempt);
    }
}
