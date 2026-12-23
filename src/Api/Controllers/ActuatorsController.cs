using Accounts;
using Actuators;
using Api.Mappers;
using Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Execution elements: Home Assistant switches the platform can turn on and off, such as the boiler relay.</summary>
[ApiController]
[Route("api/v1/actuators")]
public class ActuatorsController(IActuatorCatalog actuators) : ControllerBase
{
    /// <summary>Lists the actuators with their current states.</summary>
    [Authorize(Policy = Policies.Operator)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ActuatorResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<ActuatorResponse>>> List(CancellationToken cancellationToken)
    {
        var list = await actuators.ListAsync(cancellationToken);
        return Ok(list.Select(a => a.ToResponse()).ToList());
    }

    /// <summary>
    /// Finds the switches in Home Assistant and updates the actuators: new ones are added without a kind, ones that
    /// are gone are flagged as missing. Kinds are kept.
    /// </summary>
    [Authorize(Policy = Policies.Administrator)]
    [HttpPost("discover")]
    [ProducesResponseType<ActuatorDiscoveryResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ActuatorDiscoveryResult>> Discover(CancellationToken cancellationToken) =>
        Ok(await actuators.DiscoverAsync(cancellationToken));

    /// <summary>Says what an actuator drives, e.g. <c>{ "kind": "Boiler" }</c>, or clears it with <c>null</c>.</summary>
    /// <param name="id">The actuator's logical id, e.g. <c>centrala</c>.</param>
    /// <param name="request">The kind.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Administrator)]
    [HttpPut("{id}/kind")]
    [ProducesResponseType<ActuatorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ActuatorResponse>> SetKind(
        string id,
        SetActuatorKindRequest request,
        CancellationToken cancellationToken) =>
        Ok((await actuators.SetKindAsync(id, request.Kind, cancellationToken)).ToResponse());

    /// <summary>Turns an actuator on or off: <c>{ "on": true }</c>.</summary>
    /// <param name="id">The actuator's logical id, e.g. <c>centrala</c>.</param>
    /// <param name="request">The wanted state.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The actuator with the state Home Assistant reports right after the call.</returns>
    [Authorize(Policy = Policies.Operator)]
    [HttpPut("{id}/state")]
    [ProducesResponseType<ActuatorResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ActuatorResponse>> SetState(
        string id,
        SetActuatorStateRequest request,
        CancellationToken cancellationToken) =>
        Ok((await actuators.SwitchAsync(id, request.On!.Value, cancellationToken)).ToResponse());
}
