using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/devices")]
public class DevicesController(IDeviceCatalog deviceCatalog, ILogger<DevicesController> logger) : ControllerBase
{
    /// <summary>Lists the Home Assistant devices with their entities and current states.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<Device>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<Device>>> List(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await deviceCatalog.ListDevicesAsync(cancellationToken));
        }
        catch (SensorReadException ex)
        {
            // Home Assistant failures are upstream failures: 503 when a retry may help, 502 otherwise.
            logger.LogWarning(ex, "Listing Home Assistant devices failed ({Failure})", ex.Failure);
            return Problem(
                title: "Home Assistant request failed",
                detail: ex.Message,
                statusCode: ex.IsTransient ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status502BadGateway);
        }
    }
}
