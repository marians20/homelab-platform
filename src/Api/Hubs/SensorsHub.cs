using Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Api.Hubs;

/// <summary>
/// Pushes sensor readings to browsers as the Worker publishes them. Clients only listen:
/// every reading is sent as <see cref="ReadingEvent"/> with a <c>SensorReadingUpdate</c>. Any approved account may
/// connect; the sign-in cookie comes with the connection.
/// </summary>
[Authorize(Policy = Policies.Viewer)]
public sealed class SensorsHub : Hub
{
    public const string Path = "/hubs/sensors";

    public const string ReadingEvent = "reading";
}
