using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace HomeAssistantBridge;

/// <summary>
/// Thin typed client over the Home Assistant REST API.
/// Base address, bearer token and timeout are configured in
/// <see cref="ServiceCollectionExtensions.AddHomeAssistantBridge"/>.
/// Every failure is surfaced as <see cref="SensorReadException"/>.
/// </summary>
internal sealed class HomeAssistantClient(HttpClient http)
{
    /// <summary>
    /// Calls <c>GET /api/</c>. Returns normally when the API is up and the token is accepted.
    /// </summary>
    public async Task PingAsync(CancellationToken cancellationToken = default)
    {
        var status = await SendAsync("api/", HaJsonContext.Default.HaApiStatus, cancellationToken)
            ?? throw new SensorReadException(SensorReadFailure.NotFound, "Home Assistant API endpoint not found.");

        if (status.Message is null)
        {
            throw new SensorReadException(
                SensorReadFailure.InvalidResponse, "Home Assistant API status response had no message.");
        }
    }

    /// <summary>
    /// Calls <c>GET /api/states/{entityId}</c>. Returns <c>null</c> if the entity does not exist.
    /// </summary>
    public Task<HaState?> GetStateAsync(string entityId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);
        return SendAsync(
            $"api/states/{Uri.EscapeDataString(entityId)}",
            HaJsonContext.Default.HaState,
            cancellationToken);
    }

    /// <summary>
    /// Calls <c>GET /api/states</c>: every entity known to Home Assistant, in one round trip.
    /// </summary>
    public async Task<IReadOnlyList<HaState>> GetStatesAsync(CancellationToken cancellationToken = default) =>
        await SendAsync("api/states", HaJsonContext.Default.ListHaState, cancellationToken)
            ?? throw new SensorReadException(SensorReadFailure.InvalidResponse, "Home Assistant states endpoint not found.");

    /// <summary>
    /// Calls <c>GET /api/history/period/{from}?filter_entity_id={entityId}&amp;end_time={to}</c> with
    /// <c>minimal_response</c> and <c>no_attributes</c>. Includes the state that was current at
    /// <paramref name="from"/>. Returns an empty list when there is no history (which is also what
    /// Home Assistant answers for an unknown entity).
    /// </summary>
    public async Task<IReadOnlyList<HaHistoryEntry>> GetHistoryAsync(
        string entityId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);

        var uri = $"api/history/period/{FormatTimestamp(from)}"
                  + $"?filter_entity_id={Uri.EscapeDataString(entityId)}"
                  + $"&end_time={FormatTimestamp(to)}"
                  + "&minimal_response&no_attributes";

        var perEntity = await SendAsync(uri, HaJsonContext.Default.ListListHaHistoryEntry, cancellationToken)
            ?? throw new SensorReadException(SensorReadFailure.InvalidResponse, "Home Assistant history endpoint not found.");

        // One inner list per filtered entity; we only ever ask for one.
        return perEntity.Count == 0 ? [] : perEntity[0];
    }

    /// <summary>
    /// Calls <c>POST /api/services/{domain}/{service}</c> for one entity, e.g. <c>switch/turn_on</c>.
    /// Returns the states that changed while the call ran, which may or may not include the entity:
    /// a slow device reports its new state later.
    /// </summary>
    public async Task<IReadOnlyList<HaState>> CallServiceAsync(
        string domain,
        string service,
        string entityId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityId);

        using var body = JsonContent.Create(new HaServiceCall(entityId), HaJsonContext.Default.HaServiceCall);
        return await SendAsync(
                $"api/services/{Uri.EscapeDataString(domain)}/{Uri.EscapeDataString(service)}",
                HaJsonContext.Default.ListHaState,
                cancellationToken,
                body)
            ?? throw new SensorReadException(
                SensorReadFailure.NotFound, $"Home Assistant has no service '{domain}.{service}'.");
    }

    // ISO 8601 in UTC, as Home Assistant expects; '+' must be escaped inside a URL.
    private static string FormatTimestamp(DateTimeOffset value) =>
        Uri.EscapeDataString(value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'+00:00'", CultureInfo.InvariantCulture));

    /// <summary>Sends a GET, or a POST when <paramref name="body"/> is given, and reads the JSON answer.</summary>
    private async Task<T?> SendAsync<T>(
        string relativeUri,
        JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken,
        HttpContent? body = null)
        where T : class
    {
        HttpResponseMessage response;
        try
        {
            using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, relativeUri) { Content = body };
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout elapsed (not a caller cancellation).
            throw new SensorReadException(
                SensorReadFailure.Transient, $"Home Assistant request '{relativeUri}' timed out.", innerException: ex);
        }
        catch (TimeoutRejectedException ex)
        {
            throw new SensorReadException(
                SensorReadFailure.Transient,
                $"Home Assistant request '{relativeUri}' timed out after all retries.",
                innerException: ex);
        }
        catch (BrokenCircuitException ex)
        {
            throw new SensorReadException(
                SensorReadFailure.Transient,
                $"Home Assistant is failing repeatedly; requests are paused briefly (circuit open). '{relativeUri}' was not sent.",
                innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new SensorReadException(
                SensorReadFailure.Transient, $"Home Assistant request '{relativeUri}' failed: {ex.Message}", innerException: ex);
        }

        using (response)
        {
            switch (response.StatusCode)
            {
                case HttpStatusCode.NotFound:
                    return null;
                case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                    throw new SensorReadException(
                        SensorReadFailure.Unauthorized,
                        $"Home Assistant rejected the access token ({(int)response.StatusCode}). Check HomeAssistant:Token.");
                case >= HttpStatusCode.InternalServerError
                    or HttpStatusCode.RequestTimeout
                    or HttpStatusCode.TooManyRequests:
                    throw new SensorReadException(
                        SensorReadFailure.Transient,
                        $"Home Assistant returned {(int)response.StatusCode} for '{relativeUri}'.");
                case var code when !response.IsSuccessStatusCode:
                    throw new SensorReadException(
                        SensorReadFailure.InvalidResponse,
                        $"Home Assistant returned unexpected status {(int)code} for '{relativeUri}'.");
            }

            try
            {
                return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken)
                    ?? throw new SensorReadException(
                        SensorReadFailure.InvalidResponse, $"Home Assistant returned an empty body for '{relativeUri}'.");
            }
            catch (JsonException ex)
            {
                throw new SensorReadException(
                    SensorReadFailure.InvalidResponse,
                    $"Home Assistant returned malformed JSON for '{relativeUri}'.",
                    innerException: ex);
            }
        }
    }
}
