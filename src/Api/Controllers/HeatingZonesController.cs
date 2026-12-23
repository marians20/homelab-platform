using Accounts;
using Heating;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Heating zones: their sensors, minimum, weekly program, and manual holds and boosts.</summary>
[ApiController]
[Route("api/v1/heating/zones")]
public class HeatingZonesController(IHeatingZones zones) : ControllerBase
{
    /// <summary>Lists the zones.</summary>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ZoneInfo>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ZoneInfo>>> List(CancellationToken cancellationToken) =>
        Ok(await zones.ListAsync(cancellationToken));

    /// <summary>Reads one zone.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet("{id:int}")]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneInfo>> Get(int id, CancellationToken cancellationToken) =>
        Ok(await zones.GetAsync(id, cancellationToken));

    /// <summary>Adds a zone, with an empty program.</summary>
    /// <param name="zone">Its name, minimum (16 °C if left out), sensors and level temperatures of its own.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPost]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ZoneInfo>> Create(ZoneDefinition zone, CancellationToken cancellationToken)
    {
        var created = await zones.CreateAsync(zone, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Changes a zone's name, minimum, sensors and level temperatures. Its program and override are kept.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="zone">What the zone is now.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("{id:int}")]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneInfo>> Update(int id, ZoneDefinition zone, CancellationToken cancellationToken) =>
        Ok(await zones.UpdateAsync(id, zone, cancellationToken));

    /// <summary>Deletes a zone, with its program, override and the holidays set for it alone.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await zones.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Replaces the zone's weekly program, e.g.
    /// <c>[{ "days": ["Monday", "Friday"], "time": "06:30", "level": "Comfort", "lead": true }]</c>.
    /// </summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="program">The switching points; empty to clear the program.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("{id:int}/program")]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneInfo>> SetProgram(int id, List<SwitchPointInfo> program, CancellationToken cancellationToken) =>
        Ok(await zones.SetProgramAsync(id, program, cancellationToken));

    /// <summary>Holds the zone at a temperature until a given time: <c>{ "temperature": 22, "until": "..." }</c>.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="hold">The temperature and the end.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("{id:int}/hold")]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneInfo>> Hold(int id, HoldRequest hold, CancellationToken cancellationToken) =>
        Ok(await zones.HoldAsync(id, hold, cancellationToken));

    /// <summary>Heats the zone for a while, whatever its temperature: <c>{ "minutes": 60 }</c>.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="boost">How long.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("{id:int}/boost")]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneInfo>> Boost(int id, BoostRequest boost, CancellationToken cancellationToken) =>
        Ok(await zones.BoostAsync(id, boost, cancellationToken));

    /// <summary>Ends the zone's hold or boost; the schedule takes over again.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpDelete("{id:int}/override")]
    [ProducesResponseType<ZoneInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneInfo>> ClearOverride(int id, CancellationToken cancellationToken) =>
        Ok(await zones.ClearOverrideAsync(id, cancellationToken));
}
