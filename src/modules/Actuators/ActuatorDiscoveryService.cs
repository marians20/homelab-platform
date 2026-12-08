using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Actuators;

/// <summary>Runs <see cref="IActuatorCatalog.DiscoverAsync"/> at startup and then every interval.</summary>
internal sealed class ActuatorDiscoveryService(
    IActuatorCatalog catalog,
    IOptions<ActuatorDiscoveryOptions> options,
    ILogger<ActuatorDiscoveryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes));
        do
        {
            try
            {
                await catalog.DiscoverAsync(stoppingToken);
            }
            catch (SensorReadException ex)
            {
                logger.LogWarning("Actuator discovery failed, will retry next interval ({Failure}): {Message}", ex.Failure, ex.Message);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Most likely the database is unreachable. Keep the host running and try again next interval.
                logger.LogError(ex, "Actuator discovery failed, will retry next interval.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
