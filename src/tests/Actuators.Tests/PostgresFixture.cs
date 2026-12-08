using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using Testcontainers.PostgreSql;

namespace Actuators.Tests;

/// <summary>One real PostgreSQL in Docker, migrated once, shared by the tests of a class.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var provider = BuildProvider(new FakeDeviceCatalog(), new FakeSwitchController(), new FakeTimeProvider());
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>The actuator services over the test database, with an empty actuators table.</summary>
    public async Task<ServiceProvider> CreateAsync(FakeDeviceCatalog devices, FakeSwitchController switches, FakeTimeProvider time)
    {
        var provider = BuildProvider(devices, switches, time);
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.Actuators.ExecuteDeleteAsync();
        return provider;
    }

    private ServiceProvider BuildProvider(FakeDeviceCatalog devices, FakeSwitchController switches, FakeTimeProvider time)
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
        services.AddSingleton<ISwitchController>(switches);
        services.AddSingleton<TimeProvider>(time);
        services.AddActuators();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
