using Accounts;
using Heating;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>Exports and imports the whole configuration, to copy it from one database to another.</summary>
[ApiController]
[Route("api/v1/settings")]
public class SettingsTransferController(ISettingsTransfer transfer) : ControllerBase
{
    /// <summary>
    /// Exports the configuration: heating settings, levels, zones and programs, holidays, which sensors are polled
    /// and which actuator is the boiler. Holds and boosts are not exported.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Operator)]
    [HttpGet("export")]
    [ProducesResponseType<SettingsFile>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SettingsFile>> Export(CancellationToken cancellationToken) =>
        Ok(await transfer.ExportAsync(cancellationToken));

    /// <summary>
    /// Replaces the configuration with an exported one, all or nothing. Heating stays on or off as it is here;
    /// running holds and boosts end. Sensors and actuators this machine does not have are skipped, with a warning.
    /// </summary>
    /// <param name="file">An exported configuration.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Administrator)]
    [HttpPost("import")]
    [ProducesResponseType<SettingsImportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SettingsImportResult>> Import(SettingsFile file, CancellationToken cancellationToken) =>
        Ok(await transfer.ImportAsync(file, cancellationToken));
}
