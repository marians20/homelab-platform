# ConfigurationPlaceholders

Replaces `${NAME}` placeholders in configuration values with environment variables, so secrets stay out of
`appsettings.json`.

```json
{
  "HomeAssistant": {
    "Token": "${HOME_ASSISTANT_API_KEY}"
  }
}
```

```csharp
using ConfigurationPlaceholders;

var builder = WebApplication.CreateBuilder(args);   // or Host.CreateApplicationBuilder(args)
builder.Configuration.AddEnvironmentPlaceholders();
```

```shell
export HOME_ASSISTANT_API_KEY="<token>"
```

`configuration["HomeAssistant:Token"]` (and anything bound from it, such as options) now returns the value of
`HOME_ASSISTANT_API_KEY`.

## Rules

- Syntax: `${NAME}`, where `NAME` is letters, digits and `_`, not starting with a digit. A value can hold
  several placeholders and other text: `"https://${HA_HOST}:8123"`.
- An unset variable becomes an empty string. Let options validation (`[Required]`, `ValidateOnStart`) catch
  missing secrets.
- Anything else (`$HOME`, `${}`, `${NOT CLOSED`) is left as it is. There is no escaping and no default
  values.
- Works on every source added before it: JSON files, user secrets, environment variables, command line.
  Call `AddEnvironmentPlaceholders()` right after creating the builder, after the default sources.
  A source added later wins over the expanded value, like any later source.
- When a source reloads (for example `appsettings.json` with `reloadOnChange`), placeholders are expanded again.
- Needs a `ConfigurationManager` (`builder.Configuration` in ASP.NET Core and the generic host).

## How it works

`AddEnvironmentPlaceholders()` adds one more configuration provider. It reads the current value of every key
from the providers before it, and stores an expanded copy of each value that contains a placeholder. Being the
last provider, its copies win. It subscribes to the other providers' reload tokens to expand again after a
reload.

## Tests

```shell
dotnet test tests/ConfigurationPlaceholders.Tests
```
