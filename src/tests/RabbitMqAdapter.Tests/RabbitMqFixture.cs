using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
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

    /// <summary>
    /// Waits until <paramref name="queue"/> has a consumer. A consumer declares and binds its queue in the background,
    /// and until then a published message is dropped.
    /// </summary>
    public async Task WaitForConsumerAsync(string queue)
    {
        await using var connection = await ConnectAsync();

        for (var attempt = 0; attempt < 100; attempt++)
        {
            // A passive declare of a missing queue closes the channel, so use a fresh one each time.
            await using var channel = await connection.CreateChannelAsync();
            try
            {
                if ((await channel.QueueDeclarePassiveAsync(queue)).ConsumerCount > 0)
                {
                    return;
                }
            }
            catch (OperationInterruptedException)
            {
                // Not declared yet.
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"No consumer on {queue} after 10 s.");
    }

    /// <summary>Polls <paramref name="queue"/> for up to 5 s until it holds <paramref name="expected"/> messages; returns the last count.</summary>
    public async Task<uint> WaitForMessageCountAsync(string queue, uint expected)
    {
        await using var connection = await ConnectAsync();
        await using var channel = await connection.CreateChannelAsync();

        uint count = 0;
        for (var attempt = 0; attempt < 50; attempt++)
        {
            count = (await channel.QueueDeclarePassiveAsync(queue)).MessageCount;
            if (count == expected)
            {
                break;
            }

            await Task.Delay(100);
        }

        return count;
    }
}
