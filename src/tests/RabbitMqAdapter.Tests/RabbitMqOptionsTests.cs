using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace RabbitMqAdapter.Tests;

public sealed class RabbitMqOptionsTests
{
    [Fact]
    public void Binds_section_and_keeps_defaults()
    {
        var options = Build(new() { ["RabbitMq:Host"] = "rabbitmq", ["RabbitMq:Password"] = "secret" });

        Assert.Equal("rabbitmq", options.Host);
        Assert.Equal(5672, options.Port);
        Assert.Equal("/", options.VirtualHost);
        Assert.Equal("guest", options.UserName);
        Assert.Equal("secret", options.Password);
    }

    [Fact]
    public void Missing_host_fails_validation()
    {
        var ex = Assert.Throws<OptionsValidationException>(() => Build(new()));

        Assert.Contains("Host", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registers_the_publisher()
    {
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddRabbitMq()
            .BuildServiceProvider();

        Assert.IsType<RabbitMqPublisher>(services.GetRequiredService<IMessagePublisher>());
    }

    private static RabbitMqOptions Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddRabbitMq()
            .BuildServiceProvider()
            .GetRequiredService<IOptions<RabbitMqOptions>>()
            .Value;
    }
}
