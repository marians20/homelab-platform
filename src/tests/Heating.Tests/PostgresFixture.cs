using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;
using Persistence.Entities;
using Testcontainers.PostgreSql;

namespace Heating.Tests;

/// <summary>One real PostgreSQL in Docker, migrated once, shared by the tests of a class.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>Gets the settings as the migration left them, before any test changed them.</summary>
    public HeatingSettingsInfo SeededSettings { get; private set; } = null!;

    /// <summary>Gets the level temperatures as the migration left them.</summary>
    public IReadOnlyDictionary<HeatingLevel, decimal> SeededLevels { get; private set; } = null!;

    /// <summary>Adds valve actuators: <c>living-valve</c> is <c>switch.living_valve</c>.</summary>
    public static async Task AddValvesAsync(IServiceProvider services, params string[] ids)
    {
        await using var db = await services.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        db.Actuators.AddRange(ids.Select(id => new Actuator
        {
            LogicalId = id,
            EntityId = ValveEntityId(id),
            Name = id,
            Kind = ActuatorKind.Valve,
        }));
        await db.SaveChangesAsync();
    }

    /// <summary>The entity id <see cref="AddValvesAsync"/> gives a valve.</summary>
    public static string ValveEntityId(string id) => $"switch.{id.Replace('-', '_')}";

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var provider = BuildProvider(new FakeTimeProvider());
        await using (var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync())
        {
            await db.Database.MigrateAsync();
        }

        var setup = provider.GetRequiredService<IHeatingSetup>();
        SeededSettings = await setup.GetSettingsAsync();
        SeededLevels = await setup.GetLevelsAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// The heating services over the test database, back to what the migration seeds, with the given temperature
    /// sensors and the boiler actuator <c>centrala</c>.
    /// </summary>
    public async Task<ServiceProvider> CreateAsync(FakeTimeProvider time, params string[] sensorIds)
    {
        var provider = BuildProvider(time);
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.HeatingZones.ExecuteDeleteAsync();
        await db.HeatingHolidays.ExecuteDeleteAsync();
        await db.TemperatureSensors.ExecuteDeleteAsync();
        await db.Actuators.ExecuteDeleteAsync();
        await db.HeatingStatus.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.BoilerOn, false)
            .SetProperty(x => x.LastSwitchedAt, (DateTimeOffset?)null)
            .SetProperty(x => x.EvaluatedAt, (DateTimeOffset?)null)
            .SetProperty(x => x.Reason, "The controller has not run yet."));
        await db.HeatingSettings.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Enabled, false)
            .SetProperty(x => x.BoilerActuatorId, (string?)null)
            .SetProperty(x => x.TimeZone, "Europe/Bucharest")
            .SetProperty(x => x.FrostFloor, 5m)
            .SetProperty(x => x.TurnOnBelow, 0.3m)
            .SetProperty(x => x.TurnOffAbove, 0.2m)
            .SetProperty(x => x.MinimumOnMinutes, 5)
            .SetProperty(x => x.MinimumOffMinutes, 5)
            .SetProperty(x => x.GuardMargin, 0.5m)
            .SetProperty(x => x.LeadCeiling, 1.5m)
            .SetProperty(x => x.MaximumRunMinutes, 240)
            .SetProperty(x => x.StaleAfterMinutes, 240));
        foreach (var (level, temperature) in new[] { (HeatingLevel.Comfort, 21m), (HeatingLevel.Eco, 18m), (HeatingLevel.Night, 17m), (HeatingLevel.Frost, 7m) })
        {
            await db.HeatingLevels.Where(l => l.Level == level).ExecuteUpdateAsync(l => l.SetProperty(x => x.Temperature, temperature));
        }

        db.TemperatureSensors.AddRange(sensorIds.Select(id => new TemperatureSensor
        {
            LogicalId = id,
            EntityId = $"sensor.{id.Replace('-', '_')}",
            Name = id,
            Enabled = true,
        }));
        db.Actuators.Add(new Actuator { LogicalId = "centrala", EntityId = "switch.centrala", Name = "Centrala", Kind = ActuatorKind.Boiler });
        await db.SaveChangesAsync();
        return provider;
    }

    private ServiceProvider BuildProvider(FakeTimeProvider time)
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
        services.AddSingleton<TimeProvider>(time);
        services.AddHeating();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
