using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Errors;

namespace Persistence;

public static class ServiceCollectionExtensions
{
    public const string ConnectionStringName = "Postgres";

    /// <summary>
    /// Registers <see cref="HomelabDbContext"/> (scoped) and <see cref="IDbContextFactory{HomelabDbContext}"/>
    /// (singleton, for services that outlive a scope) on the <c>ConnectionStrings:Postgres</c> connection string, and a
    /// startup step that applies pending migrations before the other hosted services start.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ErrorReporting.CodedException">The connection string is missing (<c>DB-0001</c>).</exception>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Throw.ConnectionStringMissing(ConnectionStringName);
        }

        services.AddDbContextFactory<HomelabDbContext>(options => Configure(options, connectionString));

        // Registered here, so it runs before hosted services registered later (consumers, polling).
        services.AddHostedService<DatabaseMigrator>();

        return services;
    }

    internal static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure())
            .UseSnakeCaseNamingConvention();
}
