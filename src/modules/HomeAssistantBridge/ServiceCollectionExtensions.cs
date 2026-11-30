using System.Net.Http.Headers;
using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Home Assistant adapter, bound to the <c>HomeAssistant</c> configuration section.
    /// Configuration is validated at startup, so a missing URL or token fails fast.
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
            ConfigureHttpClient(http, sp.GetRequiredService<IOptions<HomeAssistantOptions>>().Value));

        services.AddTransient<ISensorReader, HomeAssistantSensorReader>();

        return services;
    }

    // "domain.object_id", e.g. sensor.living_room_temperature
    private static bool IsEntityId(string? value) =>
        value is not null
        && value.Trim() is var v
        && v.IndexOf('.') is > 0 and var dot
        && dot < v.Length - 1
        && !v.Any(char.IsWhiteSpace);

    internal static void ConfigureHttpClient(HttpClient http, HomeAssistantOptions options)
    {
        // Trailing slash so relative paths like "api/states/x" resolve correctly,
        // also when HA is served under a sub-path.
        var baseUrl = options.BaseUrl!.AbsoluteUri;
        http.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
        http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Token);
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }
}
