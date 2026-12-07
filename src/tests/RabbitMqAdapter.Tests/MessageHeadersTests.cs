using System.Text;
using RabbitMQ.Client;

namespace RabbitMqAdapter.Tests;

public sealed class MessageHeadersTests
{
    [Fact]
    public void First_delivery_is_attempt_one_with_its_own_routing_key()
    {
        var context = MessageHeaders.ReadContext(new BasicProperties { MessageId = "id-1" }, "sensor.kitchen", redelivered: false);

        Assert.Equal(new MessageContext("id-1", "sensor.kitchen", Redelivered: false, Attempt: 1), context);
    }

    [Fact]
    public void Retried_message_reports_its_attempt_and_original_routing_key()
    {
        // As the broker returns them: an int stays an int, a string comes back as bytes.
        var properties = new BasicProperties
        {
            Headers = new Dictionary<string, object?>
            {
                [MessageHeaders.Attempt] = 3,
                [MessageHeaders.OriginalRoutingKey] = Encoding.UTF8.GetBytes("sensor.kitchen"),
            },
        };

        var context = MessageHeaders.ReadContext(properties, "orders.queue", redelivered: false);

        Assert.Equal(3, context.Attempt);
        Assert.Equal("sensor.kitchen", context.RoutingKey);
    }
}
