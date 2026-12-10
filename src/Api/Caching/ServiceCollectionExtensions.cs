using HomeAssistantBridge.Abstractions;

namespace Api.Caching;

/// <summary>Registers the sensor reading cache.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Puts <see cref="CachedSensorReader"/> in front of the registered <see cref="ISensorReader"/>. Readings are kept
    /// in memory, and in Redis too when <c>ConnectionStrings:Redis</c> is set. Call after <c>AddHomeAssistantBridge</c>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">Where the Redis connection string is read from.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddSensorReadingCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHybridCache();
        if (configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redis;
                options.InstanceName = "api:";
            });
        }

        services.AddSingleton<SensorReadingCache>();

        var reader = services.Single(d => d.ServiceType == typeof(ISensorReader));
        var readerType = reader.ImplementationType
            ?? throw new InvalidOperationException("The sensor reader to cache must be registered by type.");
        services.Remove(reader);
        services.Add(ServiceDescriptor.Describe(
            typeof(ISensorReader),
            sp => new CachedSensorReader(
                (ISensorReader)ActivatorUtilities.CreateInstance(sp, readerType),
                sp.GetRequiredService<SensorReadingCache>()),
            reader.Lifetime));

        return services;
    }
}
