using Accounts;
using Api.Models;
using Heating;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Persistence.Entities;

namespace Api.Controllers;

/// <summary>The heating's global settings, the temperatures of the levels, and every zone's target right now.</summary>
[ApiController]
[Route("api/v1/heating")]
public class HeatingController(IHeatingSetup heating) : ControllerBase
{
    /// <summary>Reads the settings: the global switch, the boiler, the time zone and how the controller behaves.</summary>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet("settings")]
    [ProducesResponseType<HeatingSettingsInfo>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HeatingSettingsInfo>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await heating.GetSettingsAsync(cancellationToken));

    /// <summary>Replaces the settings. Every field is sent.</summary>
    /// <param name="settings">The new settings.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Administrator)]
    [HttpPut("settings")]
    [ProducesResponseType<HeatingSettingsInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<HeatingSettingsInfo>> UpdateSettings(HeatingSettingsInfo settings, CancellationToken cancellationToken) =>
        Ok(await heating.UpdateSettingsAsync(settings, cancellationToken));

    /// <summary>Turns the heating on or off: <c>{ "enabled": true }</c>. The other settings are kept.</summary>
    /// <param name="request">On or off.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("enabled")]
    [ProducesResponseType<HeatingSettingsInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<HeatingSettingsInfo>> SetEnabled(SetHeatingEnabledRequest request, CancellationToken cancellationToken) =>
        Ok(await heating.SetEnabledAsync(request.Enabled!.Value, cancellationToken));

    /// <summary>Reads the temperature of every level, e.g. <c>{ "Comfort": 21, "Eco": 18, ... }</c>.</summary>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet("levels")]
    [ProducesResponseType<IReadOnlyDictionary<HeatingLevel, decimal>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyDictionary<HeatingLevel, decimal>>> GetLevels(CancellationToken cancellationToken) =>
        Ok(await heating.GetLevelsAsync(cancellationToken));

    /// <summary>Changes the temperature of the levels sent, e.g. <c>{ "Comfort": 21.5 }</c>; the others are kept.</summary>
    /// <param name="temperatures">The new temperatures, in °C, 5 to 30.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("levels")]
    [ProducesResponseType<IReadOnlyDictionary<HeatingLevel, decimal>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyDictionary<HeatingLevel, decimal>>> SetLevels(
        Dictionary<HeatingLevel, decimal> temperatures,
        CancellationToken cancellationToken) =>
        Ok(await heating.SetLevelsAsync(temperatures, cancellationToken));

    /// <summary>Every zone's target right now, and what decided it: off, a hold, a boost, a holiday or the program.</summary>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet("targets")]
    [ProducesResponseType<IReadOnlyList<ZoneTargetInfo>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ZoneTargetInfo>>> GetTargets(CancellationToken cancellationToken) =>
        Ok(await heating.GetTargetsAsync(cancellationToken));

    /// <summary>
    /// What the controller last decided about the boiler and why, and each zone as it saw it: temperature, target, and
    /// whether it asked for heat. The controller runs in the Worker every minute.
    /// </summary>
    [Authorize(Policy = Policies.Viewer)]
    [HttpGet("status")]
    [ProducesResponseType<HeatingStatusInfo>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HeatingStatusInfo>> GetStatus(CancellationToken cancellationToken) =>
        Ok(await heating.GetStatusAsync(cancellationToken));
}
