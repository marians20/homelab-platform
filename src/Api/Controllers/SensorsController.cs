using Api.Mappers;
using Api.Models;
using Microsoft.AspNetCore.Mvc;
using SensorCatalog;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/sensors")]
public class SensorsController(ISensorCatalog catalog) : ControllerBase
{
    /// <summary>Lists the catalog's temperature sensors with their current values.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SensorResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<SensorResponse>>> List(CancellationToken cancellationToken)
    {
        var sensors = await catalog.ListAsync(cancellationToken);
        return Ok(sensors.Select(s => s.ToResponse()).ToList());
    }

    /// <summary>
    /// Finds the temperature sensors in Home Assistant and updates the catalog: new ones are added enabled,
    /// ones that are gone are flagged as missing.
    /// </summary>
    [HttpPost("discover")]
    [ProducesResponseType<DiscoveryResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DiscoveryResult>> Discover(CancellationToken cancellationToken) =>
        Ok(await catalog.DiscoverAsync(cancellationToken));
}
