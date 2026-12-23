using Accounts;
using Api.Mappers;
using System.ComponentModel.DataAnnotations;
using Api.Models;
using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SensorCatalog;

namespace Api.Controllers;

[ApiController]
[Route("api/v1/sensors")]
public class SensorsController(ISensorCatalog catalog, ISensorReader reader, TimeProvider time) : ControllerBase
{
    /// <summary>Lists the catalog's temperature sensors with their current values.</summary>
    [Authorize(Policy = Policies.Viewer)]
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
    [Authorize(Policy = Policies.Administrator)]
    [HttpPost("discover")]
    [ProducesResponseType<DiscoveryResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DiscoveryResult>> Discover(CancellationToken cancellationToken) =>
        Ok(await catalog.DiscoverAsync(cancellationToken));

    /// <summary>
    /// The sensor's values over the last <paramref name="hours"/> hours, oldest first. The first point is the value
    /// that was current when the period started, so it can be older than the period.
    /// </summary>
    /// <param name="id">Logical sensor id, e.g. <c>kitchen-thermometer-temperature</c>.</param>
    /// <param name="hours">How far back to go, 1 to 168 (a week).</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet("{id}/history")]
    [ProducesResponseType<IReadOnlyList<SensorHistoryPointResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<SensorHistoryPointResponse>>> History(
        string id,
        [FromQuery, Range(1, 168)] int hours = 24,
        CancellationToken cancellationToken = default)
    {
        var to = time.GetUtcNow();
        var points = await reader.GetHistoryAsync(id, to.AddHours(-hours), to, cancellationToken);
        return Ok(points.Select(p => p.ToResponse()).ToList());
    }
}
