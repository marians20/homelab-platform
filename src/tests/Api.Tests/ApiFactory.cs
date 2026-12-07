using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api.Tests;

/// <summary>Runs the real API in memory, with Home Assistant replaced by <see cref="FakeDeviceCatalog"/>.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeDeviceCatalog DeviceCatalog { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // appsettings.json ships with an empty token, which fails options validation at startup.
        builder.UseSetting("HomeAssistant:Token", "test-token");

        // Keep the message consumers away from any real broker on this machine: they would take its messages.
        // Against an unreachable host they just keep retrying in the background.
        builder.UseSetting("RabbitMq:Host", "rabbitmq.invalid");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDeviceCatalog>();
            services.AddSingleton<IDeviceCatalog>(DeviceCatalog);
        });
    }
}

public sealed class FakeDeviceCatalog : IDeviceCatalog
{
    public Func<IReadOnlyList<Device>> Handler { get; set; } = () => [];

    public Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Handler());
}
