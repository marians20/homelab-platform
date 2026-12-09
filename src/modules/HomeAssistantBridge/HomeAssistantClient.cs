using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;
using HomeAssistantBridge.Errors;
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
    /// From this many entities upwards, one <c>GET /api/states</c> (every entity, about 0.5 KB each) is read instead of
    /// one request per entity. With a couple of hundred entities the full list is about 100 KB, so reading a few
    /// entities one by one, in parallel, is far cheaper.
    /// </summary>
    internal const int BulkThreshold = 16;

    /// <summary>
    /// Calls <c>GET /api/</c>. Returns normally when the API is up and the token is accepted.
    /// </summary>
    public async Task PingAsync(CancellationToken cancellationToken = default)
    {
        var status = await SendAsync("api/", HaJsonContext.Default.HaApiStatus, cancellationToken)
            ?? Throw.ApiNotFound<HaApiStatus>();

        if (status.Message is null)
        {
            Throw.ApiStatusWithoutMessage();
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
            ?? Throw.StatesEndpointMissing<List<HaState>>();

    /// <summary>
    /// Reads the states of <paramref name="entityIds"/>: one <c>GET /api/states/{entityId}</c> each, in parallel, or a
    /// single <c>GET /api/states</c> from <see cref="BulkThreshold"/> entities upwards.
    /// </summary>
    /// <param name="entityIds">The entities to read; duplicates are read once.</param>
    /// <param name="cancellationToken">Cancels the calls.</param>
    /// <returns>The state of each entity Home Assistant knows; unknown entities are left out.</returns>
    public async Task<Dictionary<string, HaState>> GetStatesAsync(
        IReadOnlyCollection<string> entityIds,
        CancellationToken cancellationToken = default)
    {
        var wanted = entityIds.Distinct(StringComparer.Ordinal).ToList();
        var byEntity = new Dictionary<string, HaState>(wanted.Count, StringComparer.Ordinal);
        if (wanted.Count >= BulkThreshold)
        {
            var set = wanted.ToHashSet(StringComparer.Ordinal);
            foreach (var state in await GetStatesAsync(cancellationToken))
            {
                if (set.Contains(state.EntityId))
                {
                    byEntity.TryAdd(state.EntityId, state);
                }
            }

            return byEntity;
        }

        var states = await Task.WhenAll(wanted.Select(e => GetStateAsync(e, cancellationToken)));
        for (var i = 0; i < wanted.Count; i++)
        {
            if (states[i] is { } state)
            {
                byEntity[wanted[i]] = state;
            }
        }

        return byEntity;
    }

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
            ?? Throw.HistoryEndpointMissing<List<List<HaHistoryEntry>>>();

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
            ?? Throw.ServiceNotFound<List<HaState>>(domain, service);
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
            return Throw.RequestTimedOut<T>(relativeUri, ex);
        }
        catch (TimeoutRejectedException ex)
        {
            return Throw.RequestTimedOutAfterRetries<T>(relativeUri, ex);
        }
        catch (BrokenCircuitException ex)
        {
            return Throw.CircuitOpen<T>(relativeUri, ex);
        }
        catch (HttpRequestException ex)
        {
            return Throw.RequestFailed<T>(relativeUri, ex);
        }

        using (response)
        {
            switch (response.StatusCode)
            {
                case HttpStatusCode.NotFound:
                    return null;
                case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                    return Throw.TokenRejected<T>((int)response.StatusCode);
                case >= HttpStatusCode.InternalServerError
                    or HttpStatusCode.RequestTimeout
                    or HttpStatusCode.TooManyRequests:
                    return Throw.ServerError<T>((int)response.StatusCode, relativeUri);
                case var code when !response.IsSuccessStatusCode:
                    return Throw.UnexpectedStatus<T>((int)code, relativeUri);
            }

            try
            {
                return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken)
                    ?? Throw.EmptyBody<T>(relativeUri);
            }
            catch (JsonException ex)
            {
                return Throw.MalformedJson<T>(relativeUri, ex);
            }
        }
    }
}
