using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace RabbitMqAdapter.Reliability.Tests;

public sealed class RegistrationTests
{
    [Fact]
    public void Publisher_reliability_wraps_the_publisher_before_AddRabbitMq()
    {
        var services = NewServices().AddRabbitMqPublisherReliability().AddRabbitMq();

        Assert.IsType<ReliableMessagePublisher>(services.BuildServiceProvider().GetRequiredService<IMessagePublisher>());
    }

    [Fact]
    public void Publisher_reliability_wraps_the_publisher_after_AddRabbitMq()
    {
        var services = NewServices().AddRabbitMq().AddRabbitMqPublisherReliability();

        Assert.IsType<ReliableMessagePublisher>(services.BuildServiceProvider().GetRequiredService<IMessagePublisher>());
    }

    [Fact]
    public void Out_of_range_consumer_options_fail_at_registration()
    {
        var subscription = new MessageSubscription("sensors", "api.sensors");

        Assert.Throws<ValidationException>(() =>
            NewServices().AddReliableRabbitMqConsumer<Ping, ScriptedHandler>(subscription, o => o.MaxAttempts = 0));
    }

    [Fact]
    public void Out_of_range_publisher_options_fail_at_registration()
    {
        Assert.Throws<ValidationException>(() =>
            NewServices().AddRabbitMqPublisherReliability(o => o.BreakerFailureRatio = 2));
    }

    private static IServiceCollection NewServices() =>
        new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
}
