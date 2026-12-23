# Error codes

Every error the platform reports on purpose has a code. The Api returns it as `code` in the Problem Details, next to
the filled-in message as `detail`:

```json
{ "status": 404, "title": "Not found", "detail": "There is no heating zone 7.", "code": "HEAT-0001" }
```

A code is a project prefix and four digits. It never changes or gets reused once released, so a client can rely on
it. Placeholders such as `{ZoneId}` are filled in when the error is raised. The catalogs are the `Errors/Error.cs`
file of each project; see [ErrorReporting](../libs/ErrorReporting/README.md) for how to add one.

| Prefix | Project |
|---|---|
| `HA` | [HomeAssistantBridge](../modules/HomeAssistantBridge/README.md): reading sensors, switches and devices from Home Assistant |
| `HEAT` | [Heating](../modules/Heating/README.md): zones, programs, holidays, settings, import |
| `ACC` | [Accounts](../modules/Accounts/README.md): sign-in, accounts and roles |
| `ACT` | [Actuators](../modules/Actuators/README.md): switches the platform drives |
| `DB` | Persistence: the database |
| `CFG` | [ConfigurationPlaceholders](../libs/ConfigurationPlaceholders/README.md): configuration at startup |

The HTTP column is what the Api answers. A Home Assistant failure is an upstream failure: **503** when trying again
later may help, **502** when it will not without a fix. Startup errors (`DB`, `CFG`) stop the app before it serves
any request; 500 is what the Api would answer if one ever reached it. A refused sign-in is **401** (an
`UnauthorizedException`). A caller who is signed in but may not do something gets a plain **403** from the policy
check, with no code.

## Home Assistant (`HA`)

| Code | Name | HTTP | Message | Explanation |
|---|---|---|---|---|
| `HA-0001` | ApiNotFound | 502 | Home Assistant API endpoint not found. | `GET /api/` answered 404. `HomeAssistant:BaseUrl` points at something that is not Home Assistant, or at the wrong path. |
| `HA-0002` | ApiStatusWithoutMessage | 502 | Home Assistant API status response had no message. | `GET /api/` answered, but not with Home Assistant's usual `{"message": "API running."}`. Usually a proxy in between. |
| `HA-0003` | StatesEndpointMissing | 502 | Home Assistant states endpoint not found. | `GET /api/states` answered 404. Check the base URL and the Home Assistant version. |
| `HA-0004` | HistoryEndpointMissing | 502 | Home Assistant history endpoint not found. | `GET /api/history/period/…` answered 404. The `history` integration may be disabled in Home Assistant. |
| `HA-0005` | ServiceNotFound | 502 | Home Assistant has no service '{Domain}.{Service}'. | A service the platform calls (`switch.turn_on`, `homeassistant.update_entity`, …) does not exist in this Home Assistant. |
| `HA-0006` | RequestTimedOut | 503 | Home Assistant request '{Request}' timed out. | One request took longer than `HomeAssistant:TimeoutSeconds`. Try again; raise the timeout if it keeps happening. |
| `HA-0007` | RequestTimedOutAfterRetries | 503 | Home Assistant request '{Request}' timed out after all retries. | Every attempt timed out, up to `HomeAssistant:MaxRetries`. Home Assistant is overloaded or unreachable. |
| `HA-0008` | CircuitOpen | 503 | Home Assistant is failing repeatedly; requests are paused briefly (circuit open). '{Request}' was not sent. | Most recent requests failed, so new ones are held back for 15 s to let Home Assistant recover. Nothing was sent. |
| `HA-0009` | RequestFailed | 503 | Home Assistant request '{Request}' failed: {Reason} | The network call itself failed (DNS, connection refused, TLS). `{Reason}` is the underlying error. |
| `HA-0010` | TokenRejected | 502 | Home Assistant rejected the access token ({Status}). Check HomeAssistant:Token. | Home Assistant answered 401 or 403. The token is missing, wrong or revoked; create a new long-lived token. Not retried. |
| `HA-0011` | ServerError | 503 | Home Assistant returned {Status} for '{Request}'. | Home Assistant answered 5xx, 408 or 429. Retried automatically; this is reported once the retries run out. |
| `HA-0012` | UnexpectedStatus | 502 | Home Assistant returned unexpected status {Status} for '{Request}'. | Any other 4xx. Usually a proxy, or a Home Assistant version that changed the API. |
| `HA-0013` | EmptyBody | 502 | Home Assistant returned an empty body for '{Request}'. | The answer was successful but had no content where JSON was expected. |
| `HA-0014` | MalformedJson | 502 | Home Assistant returned malformed JSON for '{Request}'. | The answer, over REST or WebSocket, could not be read as the expected JSON. |
| `HA-0015` | HistoryEntryWithoutTimestamp | 502 | Home Assistant history entry has no timestamp. | A history point had neither `last_changed` nor `last_updated`. |
| `HA-0016` | SensorNotMapped | 404 | Sensor '{SensorId}' is not mapped to a Home Assistant entity. Add it under HomeAssistant:Sensors or to the sensor catalog. | The logical sensor id is in neither the configuration nor the sensor catalog. Run discovery, or check the id. No request is sent. |
| `HA-0017` | EntityNotFound | 502 | Sensor '{SensorId}' maps to entity '{EntityId}', which Home Assistant does not know. | The mapping exists, but the entity is gone from Home Assistant (renamed or removed). Run discovery or fix the mapping. |
| `HA-0018` | SwitchNotFound | 502 | Home Assistant does not know '{EntityId}'. | The switch to set does not exist in Home Assistant. Run actuator discovery. |
| `HA-0019` | EmptyCommandResult | 502 | Home Assistant returned an empty result for '{Command}'. | A WebSocket command (e.g. a registry list) succeeded but returned nothing. |
| `HA-0020` | CommandTimedOut | 503 | Home Assistant WebSocket command '{Command}' timed out after {Seconds}s. | No answer to a WebSocket command within `HomeAssistant:TimeoutSeconds`. |
| `HA-0021` | WebSocketFailed | 503 | Home Assistant WebSocket connection failed: {Reason} | The WebSocket connection could not be opened or broke while sending. |
| `HA-0022` | ClosedDuringAuthentication | 503 | Home Assistant closed the WebSocket connection during authentication. | Home Assistant hung up before the handshake finished. Usually a restart in progress. |
| `HA-0023` | UnexpectedHandshake | 502 | Unexpected Home Assistant WebSocket message '{Actual}' during authentication (expected '{Expected}'). | The handshake did not follow Home Assistant's protocol. Usually a proxy that does not pass WebSockets through. |
| `HA-0024` | CommandRefused | 502 or 503 | Home Assistant refused '{Command}': {HaCode} - {HaMessage}. | Home Assistant answered a WebSocket command with an error. 503 when its code is `timeout`, `unknown_error` or `home_assistant_error`, 502 otherwise. |
| `HA-0025` | CommandRefusedUnauthorized | 502 | Home Assistant refused '{Command}': {HaCode} - {HaMessage}. Some commands (such as the registries) may require the token of an admin user. | The token works but may not run this command. Use the token of an admin user. |
| `HA-0026` | ConnectionClosedRetry | 503 | Home Assistant WebSocket connection closed; retry the command. | The connection closed just as the command was about to be sent. The next attempt reconnects. |
| `HA-0027` | WebSocketTokenRejected | 502 | Home Assistant rejected the access token over WebSocket: {Reason}. Check HomeAssistant:Token. | Same as `HA-0010`, over WebSocket. |
| `HA-0028` | ConnectionClosed | 503 | Home Assistant closed the WebSocket connection. | Home Assistant ended the connection; commands still waiting fail with this. The next command reconnects. |
| `HA-0029` | ClientStopped | 503 | The Home Assistant WebSocket client was stopped. | The app is shutting down; commands still waiting fail with this. |
| `HA-0030` | ConnectionLost | 503 | Home Assistant WebSocket connection lost: {Reason} | The connection broke while waiting for messages; commands still waiting fail with this. The next command reconnects. |

## Heating (`HEAT`)

| Code | Name | HTTP | Message | Explanation |
|---|---|---|---|---|
| `HEAT-0001` | ZoneNotFound | 404 | There is no heating zone {ZoneId}. | The zone in the URL does not exist, or was deleted. |
| `HEAT-0002` | HolidayNotFound | 404 | There is no holiday {HolidayId}. | The holiday in the URL does not exist, or was deleted. |
| `HEAT-0003` | HoldInThePast | 400 | A hold must end in the future. | A hold's `until` is now or earlier. |
| `HEAT-0004` | SwitchPointWithoutDays | 400 | Every switching point needs at least one day. | A point of the weekly program has an empty `days` list. |
| `HEAT-0005` | SwitchPointClash | 400 | Two switching points are set for {Day} at {Time:HH\:mm}. | Two points of the same program switch on the same day at the same time; keep one. |
| `HEAT-0006` | ZoneNameTaken | 400 | There is already a zone named '{Zone}'. | Zone names are unique, without regard to case. |
| `HEAT-0007` | UnknownSensors | 400 | Unknown sensors: {Sensors}. | A zone names sensors that are not in the sensor catalog. Run discovery, or check the ids. |
| `HEAT-0008` | UnknownTimeZone | 400 | '{TimeZone}' is not a known time zone. | The settings (or an imported file) name a time zone the server does not know. Use an IANA id such as `Europe/Bucharest`. |
| `HEAT-0009` | UnknownBoiler | 400 | There is no actuator '{ActuatorId}'. | The settings name a boiler actuator that does not exist. Run actuator discovery, or leave it empty to use the actuator of kind Boiler. |
| `HEAT-0010` | TemperatureOutOfRange | 400 | {What} must be between {Lowest} and {Highest} °C, not {Temperature}. | A level, a zone's minimum, a hold or a zone's own level is outside 5–30 °C. `{What}` says which. |
| `HEAT-0011` | SettingsFileVersion | 400 | This is a version {Version} file; only version {CurrentVersion} can be imported. | The imported file was exported by another version of the platform. Nothing was changed. |
| `HEAT-0012` | DuplicateZoneInFile | 400 | There are two zones named '{Zone}'. | The imported file has two zones with the same name. Nothing was changed. |
| `HEAT-0013` | ZoneInFileInvalid | 400 | '{Zone}': {Reason} | A zone of the imported file is refused; `{Reason}` is the message of the error that refused it (e.g. `HEAT-0005`). Nothing was changed. |
| `HEAT-0014` | HolidayInFileEndsBeforeStart | 400 | The holiday '{Holiday}' ends before it starts. | A holiday of the imported file ends at or before its start. Nothing was changed. |
| `HEAT-0015` | HolidayZoneNotInFile | 400 | The holiday '{Holiday}' is for the zone '{Zone}', which is not in the file. | A holiday of the imported file names a zone the file does not have. Nothing was changed. |
| `HEAT-0016` | HolidayEndsBeforeStart | 400 | A holiday must end after it starts. | A holiday's `end` is at or before its `start`. |
| `HEAT-0017` | HolidayZoneNotFound | 400 | There is no heating zone {ZoneId}. | A holiday names a zone that does not exist. A 400, unlike `HEAT-0001`: the zone is in the body, not the URL. |
| `HEAT-0018` | UnknownValves | 400 | Unknown valves: {Actuators}. | A zone names valves that are not in the actuator catalog. Run actuator discovery, or check the ids. |
| `HEAT-0019` | BoilerAsValve | 400 | '{ActuatorId}' is the boiler; it cannot be a zone's valve. | A zone names the boiler actuator (the one in the settings, else the one of kind Boiler) as one of its valves. |

## Accounts (`ACC`)

| Code | Name | HTTP | Message | Explanation |
|---|---|---|---|---|
| `ACC-0001` | EmailTaken | 400 | An account with the email '{Email}' already exists. | Registering with an email that has an account. Sign in instead. |
| `ACC-0002` | AccountRejected | 400 | The account was not saved: {Reasons} | Identity refused the account, most often a password shorter than 10 characters. `{Reasons}` is its own text. Also raised when a role change could not be saved. |
| `ACC-0003` | WrongCredentials | 401 | Wrong email or password. | The email has no account, or the password is wrong. The message does not say which, on purpose. Each wrong password counts toward the lockout. |
| `ACC-0004` | LockedOut | 401 | Too many failed sign-ins: try again in a few minutes. | Five wrong passwords in a row lock the account for 15 minutes. |
| `ACC-0005` | UserNotFound | 404 | There is no account {UserId}. | The account in the URL of `PUT users/{id}/role` or `DELETE users/{id}` does not exist, or was deleted. |
| `ACC-0006` | LastAdmin | 400 | '{User}' is the last admin: make someone else admin first. | A role change or a delete that would leave no admin. Give another account the Admin role first. |
| `ACC-0007` | OwnAccount | 400 | You cannot change or delete your own account here. | An admin tried to change the role of, or delete, the account they are signed in with. Ask another admin. |
| `ACC-0008` | UnknownProvider | 404 | Sign-in with '{Provider}' is not set up. | `GET auth/external/{provider}` names a provider that is not Google, GitHub or Facebook, or has no client id and secret in the settings. |
| `ACC-0009` | UnknownRole | 400 | '{Role}' is not a role; use Admin, User or Guest. | `PUT users/{id}/role` names another role. Send `null` to make an account wait for approval. |
| `ACC-0010` | ReturnUrlNotAllowed | 400 | The return address '{Url}' is not allowed. | `returnUrl` of a provider sign-in is not a path on the site, nor an address on the site's origin or in `Cors:AllowedOrigins`. |
| `ACC-0011` | ExternalEmailTaken | `loginError` | An account with the email '{Email}' already exists. Sign in to it, then connect {Provider} from the account menu. | A provider sign-in whose email belongs to another account. Accounts are never merged by email. |
| `ACC-0012` | ExternalLoginFailed | `loginError` | Sign-in with {Provider} did not complete. | The provider's answer could not be used, the account could not be created, or the person who asked to connect a provider is no longer signed in. |
| `ACC-0013` | ExternalLoginTaken | `loginError` | This {Provider} login already belongs to another account. | Connecting a provider login that another account already has. |

`ACC-0011` to `ACC-0013` happen while the browser is moving between the Api and a provider, so there is no HTTP
answer to put them in. The Api sends the browser back to the return address with the message in the query parameter
`loginError` (and no `code`), and the login screen shows it.

## Actuators (`ACT`)

| Code | Name | HTTP | Message | Explanation |
|---|---|---|---|---|
| `ACT-0001` | ActuatorNotFound | 404 | There is no actuator '{ActuatorId}'. Run discovery, or check the id. | No actuator has that logical id. Discovery adds switches found in Home Assistant. |

## Persistence (`DB`)

| Code | Name | HTTP | Message | Explanation |
|---|---|---|---|---|
| `DB-0001` | ConnectionStringMissing | 500 | Connection string 'ConnectionStrings:{Name}' is missing. | The app does not start. Set `ConnectionStrings:Postgres` in user secrets locally, or `ConnectionStrings__Postgres` in Docker. |

## Configuration (`CFG`)

| Code | Name | HTTP | Message | Explanation |
|---|---|---|---|---|
| `CFG-0001` | NotAConfigurationManager | 500 | Environment placeholders need a {Needed}; use AddEnvironmentPlaceholders(). | The app does not start. The `${ENV_VAR}` placeholders were added to a configuration builder that is not the host's `ConfigurationManager`; call `builder.Configuration.AddEnvironmentPlaceholders()`. |
