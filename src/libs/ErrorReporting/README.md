# ErrorReporting

The building blocks of the platform's error reporting: an error is a **code** and a **description pattern**, and
every exception the platform throws on purpose carries the code. The Api returns it as `code` in the Problem Details,
so a client can branch on it without reading the message.

## The pieces

| Type | What it is |
|---|---|
| `ErrorDefinition` | One error: `Code` (e.g. `HEAT-0001`) and `Pattern` with named placeholders (`There is no heating zone {ZoneId}.`). `Format(values)` fills them in order, with the invariant culture; a placeholder may carry a format, as in `{Time:HH\:mm}` |
| `CodedException` | The base of every coded exception: its `Code` and the filled-in message. Answered with a 500 |
| `NotFoundException` | What the caller asked for does not exist. Answered with a 404 |
| `UnauthorizedException` | The caller could not be signed in, e.g. a wrong password. Answered with a 401 |
| `ValidationException` | A change that makes no sense. Answered with a 400 |

`SensorReadException` (HomeAssistantBridge.Abstractions) is a `CodedException` too: its `Failure` decides between
404, 502 and 503, and tells callers whether to retry.

## In each project

Each project that throws keeps two classes in an `Errors` folder:

- **`Error`**, public: the catalog, one `ErrorDefinition` per error. Codes are the project's prefix and four
  digits, and never change or get reused once released.
- **`Throw`**, internal: one `[DoesNotReturn]` method per error, which fills in the pattern and throws the right
  exception. Code calls `Throw.ZoneNotFound(id)`, never `throw new ...`. A method that returns `T` can stand where an
  expression is needed: `?? Throw.ZoneNotFound<HeatingZone>(id)`.

```csharp
// Heating/Errors/Error.cs
public static readonly ErrorDefinition ZoneNotFound = new("HEAT-0001", "There is no heating zone {ZoneId}.");

// Heating/Errors/Throw.cs
[DoesNotReturn]
public static void ZoneNotFound(int zoneId) => throw NotFound(Error.ZoneNotFound, zoneId);
```

| Project | Prefix |
|---|---|
| HomeAssistantBridge | `HA` |
| Heating | `HEAT` |
| Actuators | `ACT` |
| Persistence | `DB` |
| ConfigurationPlaceholders | `CFG` |

Argument guards (`ArgumentNullException.ThrowIfNull`, `ArgumentException` for a bad argument) stay as they are:
they report a bug in the caller, not an error a client sees.

`ErrorCatalogTests` in `Api.Tests` finds every catalog the Api references and checks that codes are unique and that
each project has one prefix of its own.
