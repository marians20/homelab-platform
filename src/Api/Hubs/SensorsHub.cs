using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

/// <summary>
/// Pushes sensor readings to browsers as the Worker publishes them. Clients only listen:
/// every reading is sent as <see cref="ReadingEvent"/> with a <c>SensorReadingUpdate</c>.
/// </summary>
public sealed class SensorsHub : Hub
{
    public const string Path = "/hubs/sensors";

    public const string ReadingEvent = "reading";
}
