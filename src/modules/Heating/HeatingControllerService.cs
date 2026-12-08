using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Heating;

/// <summary>Runs the <see cref="HeatingController"/> at startup and then every interval.</summary>
internal sealed class HeatingControllerService(
    HeatingController controller,
    IOptions<HeatingControllerOptions> options,
    ILogger<HeatingControllerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds));
        do
        {
            try
            {
                await controller.RunAsync(stoppingToken);
            }
            catch (SensorReadException ex)
            {
                // The relay keeps its state; the next run tries again.
                logger.LogWarning("Heating controller could not reach Home Assistant, will retry ({Failure}): {Message}", ex.Failure, ex.Message);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Heating controller run failed, will retry.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
