using ErrorReporting;

namespace HomeAssistantBridge.Errors;

/// <summary>The errors the Home Assistant adapter reports. Codes are <c>HA-</c> and four digits, never reused.</summary>
public static class Error
{
    public static readonly ErrorDefinition ApiNotFound = new("HA-0001", "Home Assistant API endpoint not found.");

    public static readonly ErrorDefinition ApiStatusWithoutMessage = new("HA-0002", "Home Assistant API status response had no message.");

    public static readonly ErrorDefinition StatesEndpointMissing = new("HA-0003", "Home Assistant states endpoint not found.");

    public static readonly ErrorDefinition HistoryEndpointMissing = new("HA-0004", "Home Assistant history endpoint not found.");

    public static readonly ErrorDefinition ServiceNotFound = new("HA-0005", "Home Assistant has no service '{Domain}.{Service}'.");

    public static readonly ErrorDefinition RequestTimedOut = new("HA-0006", "Home Assistant request '{Request}' timed out.");

    public static readonly ErrorDefinition RequestTimedOutAfterRetries = new("HA-0007", "Home Assistant request '{Request}' timed out after all retries.");

    public static readonly ErrorDefinition CircuitOpen = new("HA-0008", "Home Assistant is failing repeatedly; requests are paused briefly (circuit open). '{Request}' was not sent.");

    public static readonly ErrorDefinition RequestFailed = new("HA-0009", "Home Assistant request '{Request}' failed: {Reason}");

    public static readonly ErrorDefinition TokenRejected = new("HA-0010", "Home Assistant rejected the access token ({Status}). Check HomeAssistant:Token.");

    public static readonly ErrorDefinition ServerError = new("HA-0011", "Home Assistant returned {Status} for '{Request}'.");

    public static readonly ErrorDefinition UnexpectedStatus = new("HA-0012", "Home Assistant returned unexpected status {Status} for '{Request}'.");

    public static readonly ErrorDefinition EmptyBody = new("HA-0013", "Home Assistant returned an empty body for '{Request}'.");

    public static readonly ErrorDefinition MalformedJson = new("HA-0014", "Home Assistant returned malformed JSON for '{Request}'.");

    public static readonly ErrorDefinition HistoryEntryWithoutTimestamp = new("HA-0015", "Home Assistant history entry has no timestamp.");

    public static readonly ErrorDefinition SensorNotMapped = new("HA-0016", "Sensor '{SensorId}' is not mapped to a Home Assistant entity. Add it under HomeAssistant:Sensors or to the sensor catalog.");

    public static readonly ErrorDefinition EntityNotFound = new("HA-0017", "Sensor '{SensorId}' maps to entity '{EntityId}', which Home Assistant does not know.");

    public static readonly ErrorDefinition SwitchNotFound = new("HA-0018", "Home Assistant does not know '{EntityId}'.");

    public static readonly ErrorDefinition EmptyCommandResult = new("HA-0019", "Home Assistant returned an empty result for '{Command}'.");

    public static readonly ErrorDefinition CommandTimedOut = new("HA-0020", "Home Assistant WebSocket command '{Command}' timed out after {Seconds}s.");

    public static readonly ErrorDefinition WebSocketFailed = new("HA-0021", "Home Assistant WebSocket connection failed: {Reason}");

    public static readonly ErrorDefinition ClosedDuringAuthentication = new("HA-0022", "Home Assistant closed the WebSocket connection during authentication.");

    public static readonly ErrorDefinition UnexpectedHandshake = new("HA-0023", "Unexpected Home Assistant WebSocket message '{Actual}' during authentication (expected '{Expected}').");

    public static readonly ErrorDefinition CommandRefused = new("HA-0024", "Home Assistant refused '{Command}': {HaCode} - {HaMessage}.");

    public static readonly ErrorDefinition CommandRefusedUnauthorized = new("HA-0025", "Home Assistant refused '{Command}': {HaCode} - {HaMessage}. Some commands (such as the registries) may require the token of an admin user.");

    public static readonly ErrorDefinition ConnectionClosedRetry = new("HA-0026", "Home Assistant WebSocket connection closed; retry the command.");

    public static readonly ErrorDefinition WebSocketTokenRejected = new("HA-0027", "Home Assistant rejected the access token over WebSocket: {Reason}. Check HomeAssistant:Token.");

    public static readonly ErrorDefinition ConnectionClosed = new("HA-0028", "Home Assistant closed the WebSocket connection.");

    public static readonly ErrorDefinition ClientStopped = new("HA-0029", "The Home Assistant WebSocket client was stopped.");

    public static readonly ErrorDefinition ConnectionLost = new("HA-0030", "Home Assistant WebSocket connection lost: {Reason}");
}
