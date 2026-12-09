using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HomeAssistantBridge;

public static class HomeAssistantHealthCheckBuilderExtensions
{
    /// <summary>
    /// Adds a health check calling <c>GET /api/</c>. Requires <see cref="ServiceCollectionExtensions.AddHomeAssistantBridge"/>.
    /// </summary>
    public static IHealthChecksBuilder AddHomeAssistant(
        this IHealthChecksBuilder builder,
        string name = "home-assistant",
        HealthStatus failureStatus = HealthStatus.Unhealthy,
        IEnumerable<string>? tags = null,
        TimeSpan? timeout = null) =>
        builder.Add(new HealthCheckRegistration(
            name,
            sp => ActivatorUtilities.CreateInstance<HomeAssistantHealthCheck>(sp),
            failureStatus,
            tags,
            timeout));
}

/// <summary>Reports whether Home Assistant is reachable and accepts the configured token.</summary>
internal sealed class HomeAssistantHealthCheck(HomeAssistantClient client) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await client.PingAsync(cancellationToken);
            return HealthCheckResult.Healthy("Home Assistant API is reachable.");
        }
        catch (SensorReadException ex)
        {
            var data = new Dictionary<string, object> { ["failure"] = ex.Failure.ToString(), ["code"] = ex.Code };
            return new HealthCheckResult(context.Registration.FailureStatus, ex.Message, ex, data);
        }
    }
}
