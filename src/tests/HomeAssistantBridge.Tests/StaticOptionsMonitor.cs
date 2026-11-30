using Microsoft.Extensions.Options;

namespace HomeAssistantBridge.Tests;

internal sealed class StaticOptionsMonitor(HomeAssistantOptions value) : IOptionsMonitor<HomeAssistantOptions>
{
    public HomeAssistantOptions CurrentValue => value;
    public HomeAssistantOptions Get(string? name) => value;
    public IDisposable? OnChange(Action<HomeAssistantOptions, string?> listener) => null;
}
