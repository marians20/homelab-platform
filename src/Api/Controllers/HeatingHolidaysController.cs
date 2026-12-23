using Accounts;
using Heating;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Holidays and away periods, which replace the weekly programs while they last.</summary>
[ApiController]
[Route("api/v1/heating/holidays")]
public class HeatingHolidaysController(IHeatingHolidays holidays) : ControllerBase
{
    /// <summary>Lists the holidays that have not ended.</summary>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<HolidayInfo>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<HolidayInfo>>> List(CancellationToken cancellationToken) =>
        Ok(await holidays.ListAsync(cancellationToken));

    /// <summary>Adds a holiday: a period, a level, and one zone or (with no zone) every zone.</summary>
    /// <param name="holiday">What it is.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPost]
    [ProducesResponseType<HolidayInfo>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<HolidayInfo>> Create(HolidayDefinition holiday, CancellationToken cancellationToken)
    {
        var created = await holidays.CreateAsync(holiday, cancellationToken);
        return Created($"api/v1/heating/holidays/{created.Id}", created);
    }

    /// <summary>Replaces a holiday.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="holiday">What it is now.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("{id:int}")]
    [ProducesResponseType<HolidayInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HolidayInfo>> Update(int id, HolidayDefinition holiday, CancellationToken cancellationToken) =>
        Ok(await holidays.UpdateAsync(id, holiday, cancellationToken));

    /// <summary>Deletes a holiday.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await holidays.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
