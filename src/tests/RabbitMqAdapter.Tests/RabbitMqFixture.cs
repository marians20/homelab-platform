using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;

namespace RabbitMqAdapter.Tests;

/// <summary>One real RabbitMQ broker in Docker, shared by the integration tests.</summary>
public sealed class RabbitMqFixture : IAsyncLifetime
{
    private const string User = "test";
    private const string Password = "test";

    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername(User)
        .WithPassword(Password)
        .Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>Starts a host with the adapter pointed at the test broker.</summary>
    public async Task<IHost> StartHostAsync(Action<IServiceCollection> configure)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMq:Host"] = _container.Hostname,
            ["RabbitMq:Port"] = _container.GetMappedPublicPort(5672).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RabbitMq:UserName"] = User,
            ["RabbitMq:Password"] = Password,
        });
        builder.Services.AddRabbitMq();
        configure(builder.Services);

        var host = builder.Build();
        await host.StartAsync();
        return host;
    }

    /// <summary>A plain client connection, to inspect queues from the outside.</summary>
    public Task<IConnection> ConnectAsync() => new ConnectionFactory
    {
        HostName = _container.Hostname,
        Port = _container.GetMappedPublicPort(5672),
        UserName = User,
        Password = Password,
    }.CreateConnectionAsync();
}
