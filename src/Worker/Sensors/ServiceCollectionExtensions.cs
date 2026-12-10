using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Worker.Sensors;

internal static class ServiceCollectionExtensions
{
    /// <summary>
    /// Makes <see cref="PolledSensorReader"/> the <see cref="ISensorReader"/>, and keeps the registered one, which goes
    /// to Home Assistant, under <see cref="PolledSensorReader.HomeAssistantKey"/> for the poller. Call after
    /// <c>AddHomeAssistantBridge</c>.
    /// </summary>
    public static IServiceCollection AddPolledSensorReadings(this IServiceCollection services)
    {
        var reader = services.Single(d => d.ServiceType == typeof(ISensorReader) && !d.IsKeyedService);
        var readerType = reader.ImplementationType
            ?? throw new InvalidOperationException("The sensor reader must be registered by type.");
        services.Remove(reader);
        services.Add(new ServiceDescriptor(typeof(ISensorReader), PolledSensorReader.HomeAssistantKey, readerType, reader.Lifetime));

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<LatestSensorReadings>();
        services.Add(ServiceDescriptor.Describe(
            typeof(ISensorReader),
            sp => new PolledSensorReader(
                sp.GetRequiredKeyedService<ISensorReader>(PolledSensorReader.HomeAssistantKey),
                sp.GetRequiredService<LatestSensorReadings>(),
                sp.GetRequiredService<IOptions<SensorPollingOptions>>()),
            reader.Lifetime));

        return services;
    }
}
