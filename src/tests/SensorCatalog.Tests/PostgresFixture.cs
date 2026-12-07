using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using Testcontainers.PostgreSql;

namespace SensorCatalog.Tests;

/// <summary>One real PostgreSQL in Docker, migrated once, shared by the tests of a class.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var provider = BuildProvider(new FakeDeviceCatalog(), new FakeSensorReader(), new FakeTimeProvider());
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>The catalog services over the test database, with an empty sensor table.</summary>
    public async Task<ServiceProvider> CreateAsync(FakeDeviceCatalog devices, FakeSensorReader reader, FakeTimeProvider time)
    {
        var provider = BuildProvider(devices, reader, time);
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.TemperatureSensors.ExecuteDeleteAsync();
        return provider;
    }

    private ServiceProvider BuildProvider(FakeDeviceCatalog devices, FakeSensorReader reader, FakeTimeProvider time)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = _container.GetConnectionString(),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPersistence(configuration);
        services.AddSingleton<IDeviceCatalog>(devices);
        services.AddSingleton<ISensorReader>(reader);
        services.AddSingleton<TimeProvider>(time);
        services.AddSensorCatalog();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
