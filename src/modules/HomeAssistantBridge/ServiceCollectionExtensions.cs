using System.Net.Http.Headers;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.WebSockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Home Assistant adapter (<see cref="ISensorReader"/>, <see cref="ISensorReadingStream"/>,
    /// <see cref="ISwitchController"/> and <see cref="IDeviceCatalog"/>), bound to the
    /// <c>HomeAssistant</c> configuration section. Configuration is validated at startup,
    /// so a missing URL or token fails fast. Sensor readings are checked for plausibility, configured in the
    /// <c>SensorPlausibility</c> section.
    /// </summary>
    public static IServiceCollection AddHomeAssistantBridge(
        this IServiceCollection services,
        string sectionName = HomeAssistantOptions.SectionName)
    {
        services.AddOptions<HomeAssistantOptions>()
            .BindConfiguration(sectionName)
            .ValidateDataAnnotations()
            .Validate(
                o => o.BaseUrl is { IsAbsoluteUri: true } u && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp),
                $"{sectionName}:BaseUrl must be an absolute http(s) URL.")
            .Validate(
                o => o.Sensors.Values.All(IsEntityId),
                $"{sectionName}:Sensors values must be Home Assistant entity ids like 'sensor.living_room_temperature'.")
            .ValidateOnStart();

        services.AddHttpClient<HomeAssistantClient>((sp, http) =>
            {
                ConfigureHttpClient(http, sp.GetRequiredService<IOptions<HomeAssistantOptions>>().Value);

                // Timeouts are enforced per attempt and in total by the resilience pipeline below.
                http.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddStandardResilienceHandler()
            .Configure((resilience, sp) =>
                ConfigureResilience(resilience, sp.GetRequiredService<IOptions<HomeAssistantOptions>>().Value));

        services.AddOptions<SensorPlausibilityOptions>()
            .BindConfiguration(SensorPlausibilityOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<SensorPlausibility>();
        services.AddTransient<HomeAssistantSensorReader>();
        services.AddTransient<PlausibleSensorReader>();
        services.AddTransient<ISensorReader, PlausibleSensorReader>();
        services.AddTransient<ISensorReadingStream, HomeAssistantSensorStream>();
        services.AddTransient<ISwitchController, HomeAssistantSwitchController>();

        // One shared WebSocket connection for registry queries and subscriptions; disposed with the container.
        services.TryAddSingleton<IWebSocketConnectionFactory, ClientWebSocketConnectionFactory>();
        services.TryAddSingleton<HomeAssistantWebSocketClient>();
        services.AddTransient<IDeviceCatalog, HomeAssistantDeviceCatalog>();

        return services;
    }

    internal static void ConfigureHttpClient(HttpClient http, HomeAssistantOptions options)
    {
        // Trailing slash so relative paths like "api/states/x" resolve correctly,
        // also when HA is served under a sub-path.
        var baseUrl = options.BaseUrl!.AbsoluteUri;
        http.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Token);
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    /// <summary>
    /// Tunes the standard pipeline (total timeout → retry → circuit breaker → attempt timeout)
    /// for a single, low-traffic home server rather than a high-volume service.
    /// </summary>
    internal static void ConfigureResilience(HttpStandardResilienceOptions resilience, HomeAssistantOptions options)
    {
        var attemptTimeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        var retryDelay = TimeSpan.FromSeconds(1);

        resilience.AttemptTimeout.Timeout = attemptTimeout;

        resilience.Retry.MaxRetryAttempts = options.MaxRetries;
        resilience.Retry.Delay = retryDelay;
        resilience.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
        resilience.Retry.UseJitter = true;

        // Every attempt may time out, plus exponential backoff (1s, 2s, 4s, ...) with jitter headroom.
        var backoffBudget = retryDelay * (Math.Pow(2, options.MaxRetries + 1) - 1);
        resilience.TotalRequestTimeout.Timeout = (attemptTimeout * (options.MaxRetries + 1)) + backoffBudget;

        // Defaults (100 requests / 30s) never trip for a poller. Open the circuit after a handful
        // of mostly-failing attempts so an offline HA is not hammered. Sampling must be >= 2x attempt timeout.
        resilience.CircuitBreaker.MinimumThroughput = 5;
        resilience.CircuitBreaker.FailureRatio = 0.5;
        resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromTicks(
            Math.Max(TimeSpan.FromSeconds(30).Ticks, attemptTimeout.Ticks * 2));
        resilience.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
    }

    // "domain.object_id", e.g. sensor.living_room_temperature
    private static bool IsEntityId(string? value) =>
        value is not null
        && value.Trim() is var v
        && v.IndexOf('.') is > 0 and var dot
        && dot < v.Length - 1
        && !v.Any(char.IsWhiteSpace);
}
