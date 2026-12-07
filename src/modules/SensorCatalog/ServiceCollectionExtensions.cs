using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SensorCatalog;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ISensorCatalog"/>, and makes the reader resolve catalog sensors through the database.
    /// Needs <c>AddPersistence</c> and <c>AddHomeAssistantBridge</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddSensorCatalog(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddTransient<ISensorCatalog, SensorCatalogService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISensorEntityMap, CatalogSensorEntityMap>());
        return services;
    }

    /// <summary>
    /// Registers <see cref="ISensorCatalog"/> and a background service that runs discovery at startup and then
    /// every <see cref="SensorDiscoveryOptions.IntervalMinutes"/>, bound to the <c>SensorDiscovery</c> section.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddSensorDiscovery(this IServiceCollection services)
    {
        services.AddSensorCatalog();
        services.AddOptions<SensorDiscoveryOptions>()
            .BindConfiguration(SensorDiscoveryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHostedService<SensorDiscoveryService>();
        return services;
    }
}
