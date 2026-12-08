using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Heating;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IHeatingSetup"/>, <see cref="IHeatingZones"/>, <see cref="IHeatingHolidays"/> and
    /// <see cref="ISettingsTransfer"/>.
    /// Needs <c>AddPersistence</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddHeating(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddTransient<IHeatingSetup, HeatingSetup>();
        services.TryAddTransient<IHeatingZones, HeatingZones>();
        services.TryAddTransient<IHeatingHolidays, HeatingHolidays>();
        services.TryAddTransient<ISettingsTransfer, SettingsTransfer>();
        return services;
    }

    /// <summary>
    /// Registers the heating services and the controller that drives the boiler, run at startup and then every
    /// <see cref="HeatingControllerOptions.IntervalSeconds"/>, bound to the <c>HeatingController</c> section.
    /// Needs <c>AddPersistence</c> and <c>AddHomeAssistantBridge</c> (<c>ISensorReader</c>, <c>ISwitchController</c>).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddHeatingController(this IServiceCollection services)
    {
        services.AddHeating();
        services.AddOptions<HeatingControllerOptions>()
            .BindConfiguration(HeatingControllerOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddTransient<HeatingController>();
        services.AddHostedService<HeatingControllerService>();
        return services;
    }
}
