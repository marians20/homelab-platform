using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Heating;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IHeatingSetup"/>, <see cref="IHeatingZones"/> and <see cref="IHeatingHolidays"/>.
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
        return services;
    }
}
