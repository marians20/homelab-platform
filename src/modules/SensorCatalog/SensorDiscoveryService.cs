using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SensorCatalog;

/// <summary>Runs <see cref="ISensorCatalog.DiscoverAsync"/> at startup and then every interval.</summary>
internal sealed class SensorDiscoveryService(
    ISensorCatalog catalog,
    IOptions<SensorDiscoveryOptions> options,
    ILogger<SensorDiscoveryService> logger) : BackgroundService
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
                logger.DiscoveryFailedTransiently(ex.Failure, ex.Message);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Most likely the database is unreachable. Keep the host running and try again next interval.
                logger.DiscoveryCrashed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
