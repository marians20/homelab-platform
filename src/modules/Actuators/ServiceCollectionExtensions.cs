using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Actuators;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IActuatorCatalog"/>. Needs <c>AddPersistence</c> and <c>AddHomeAssistantBridge</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddActuators(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddTransient<IActuatorCatalog, ActuatorCatalog>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="IActuatorCatalog"/> and a background service that runs discovery at startup and then
    /// every <see cref="ActuatorDiscoveryOptions.IntervalMinutes"/>, bound to the <c>ActuatorDiscovery</c> section.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddActuatorDiscovery(this IServiceCollection services)
    {
        services.AddActuators();
        services.AddOptions<ActuatorDiscoveryOptions>()
            .BindConfiguration(ActuatorDiscoveryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHostedService<ActuatorDiscoveryService>();
        return services;
    }
}
