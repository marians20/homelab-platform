using Accounts;
using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/devices")]
public class DevicesController(IDeviceCatalog deviceCatalog) : ControllerBase
{
    /// <summary>Lists the Home Assistant devices with their entities and current states.</summary>
    [Authorize(Policy = Policies.Operator)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<Device>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<Device>>> List(CancellationToken cancellationToken) =>
        Ok(await deviceCatalog.ListDevicesAsync(cancellationToken));
}
