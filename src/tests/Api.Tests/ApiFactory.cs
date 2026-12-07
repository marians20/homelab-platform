using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SensorCatalog;

namespace Api.Tests;

/// <summary>
/// Runs the real API in memory, with Home Assistant replaced by <see cref="FakeDeviceCatalog"/> and the database
/// by <see cref="FakeSensorCatalog"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeDeviceCatalog DeviceCatalog { get; } = new();

    public FakeSensorCatalog SensorCatalog { get; } = new();

    public FakeSensorReader SensorReader { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // appsettings.json ships with an empty token, which fails options validation at startup.
        builder.UseSetting("HomeAssistant:Token", "test-token");

        // Keep the message consumers away from any real broker on this machine: they would take its messages.
        // Against an unreachable host they just keep retrying in the background.
        builder.UseSetting("RabbitMq:Host", "rabbitmq.invalid");

        // Never opened: the migrator is removed below and the catalog is faked.
        builder.UseSetting("ConnectionStrings:Postgres", "Host=postgres.invalid;Database=test");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDeviceCatalog>();
            services.AddSingleton<IDeviceCatalog>(DeviceCatalog);
            services.RemoveAll<ISensorReader>();
            services.AddSingleton<ISensorReader>(SensorReader);
            services.RemoveAll<ISensorCatalog>();
            services.AddSingleton<ISensorCatalog>(SensorCatalog);
            var migrator = services.Single(d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationType?.Name == "DatabaseMigrator");
            services.Remove(migrator);
        });
    }
}

public sealed class FakeDeviceCatalog : IDeviceCatalog
{
    public Func<IReadOnlyList<Device>> Handler { get; set; } = () => [];

    public Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Handler());
}

public sealed class FakeSensorCatalog : ISensorCatalog
{
    public Func<IReadOnlyList<CatalogSensor>> List { get; set; } = () => [];

    public Func<DiscoveryResult> Discover { get; set; } = () => new DiscoveryResult(0, 0, 0, 0);

    public Task<DiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Discover());

    public Task<IReadOnlyList<CatalogSensor>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(List());

    public Task<IReadOnlyList<SensorId>> GetPolledSensorIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SensorId>>([]);
}

public sealed class FakeSensorReader : ISensorReader
{
    public Func<SensorId, DateTimeOffset, DateTimeOffset, IReadOnlyList<HistoryPoint>> History { get; set; } = (_, _, _) => [];

    public List<(SensorId Id, DateTimeOffset From, DateTimeOffset To)> HistoryRequests { get; } = [];

    public Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<SensorReading>> GetManyAsync(IEnumerable<SensorId> ids, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        HistoryRequests.Add((id, from, to));
        return Task.FromResult(History(id, from, to));
    }
}
