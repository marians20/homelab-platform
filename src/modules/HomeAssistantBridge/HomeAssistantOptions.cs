using System.ComponentModel.DataAnnotations;

namespace HomeAssistantBridge;

/// <summary>
/// Configuration for the Home Assistant adapter, bound from the <c>HomeAssistant</c> section.
/// </summary>
/// <remarks>
/// Keep <see cref="Token"/> out of appsettings.json: use <c>dotnet user-secrets</c> locally
/// and the <c>HomeAssistant__Token</c> environment variable in containers.
/// </remarks>
public sealed class HomeAssistantOptions
{
    public const string SectionName = "HomeAssistant";

    /// <summary>Base address of the Home Assistant instance, e.g. <c>https://manunu.go.ro</c>.</summary>
    [Required]
    public Uri? BaseUrl { get; set; }

    /// <summary>Long-lived access token (HA profile → Security → Long-lived access tokens).</summary>
    [Required]
    public string Token { get; set; } = string.Empty;

    /// <summary>Timeout of a single HTTP attempt, in seconds.</summary>
    [Range(1, 120)]
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>
    /// How many times a transient failure (network error, timeout, 5xx, 408, 429) is retried,
    /// with exponential backoff. Authentication errors and 404s are never retried.
    /// </summary>
    [Range(1, 10)]
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Map of logical sensor id → Home Assistant entity id,
    /// e.g. <c>"living-room.temperature": "sensor.living_room_temperature"</c>.
    /// </summary>
    public Dictionary<string, string> Sensors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
