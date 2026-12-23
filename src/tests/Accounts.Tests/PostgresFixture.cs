using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Persistence;
using Testcontainers.PostgreSql;

namespace Accounts.Tests;

/// <summary>One real PostgreSQL in Docker, migrated once, shared by the tests of a class.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@home.lan";

    public const string AdminPassword = "correct horse battery";

    /// <summary>The Vite dev server, an origin a provider sign-in may return to.</summary>
    public const string DevServer = "http://localhost:5173";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>Runs the startup step that creates the first admin, as the host would.</summary>
    public static Task BootstrapAdminAsync(IServiceProvider services) =>
        services.GetServices<IHostedService>().OfType<AdminBootstrapper>().Single().StartAsync(CancellationToken.None);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var provider = BuildProvider(withAdmin: true);
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// The account services over an empty database (the migration's roles only), with Google set up and, unless told
    /// otherwise, the admin <see cref="AdminEmail"/> configured but not yet created.
    /// </summary>
    public async Task<ServiceProvider> CreateAsync(bool withAdmin = true)
    {
        var provider = BuildProvider(withAdmin);
        await using var db = await provider.GetRequiredService<IDbContextFactory<HomelabDbContext>>().CreateDbContextAsync();
        await db.Users.ExecuteDeleteAsync();
        return provider;
    }

    private ServiceProvider BuildProvider(bool withAdmin)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = _container.GetConnectionString(),
            ["Accounts:Google:ClientId"] = "test-client",
            ["Accounts:Google:ClientSecret"] = "test-secret",
            ["Accounts:ReturnOrigins:0"] = DevServer,
        };
        if (withAdmin)
        {
            settings["Accounts:Admin:Email"] = AdminEmail;
            settings["Accounts:Admin:Password"] = AdminPassword;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddPersistence(configuration);
        services.AddAccounts(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
