using Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>The accounts, for admins: approve them by giving a role, change the role, delete them.</summary>
[ApiController]
[Route("api/v1/users")]
public class UsersController(IUserAdministration users) : ControllerBase
{
    /// <summary>Lists every account, oldest first. One without a role waits for approval.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Administrator)]
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserInfo>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserInfo>>> List(CancellationToken cancellationToken) =>
        Ok(await users.ListAsync(cancellationToken));

    /// <summary>Sets an account's role: <c>{ "role": "User" }</c>, or <c>{ "role": null }</c> to make it wait again.</summary>
    /// <param name="id">The account's id.</param>
    /// <param name="request">The role.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Administrator)]
    [HttpPut("{id:int}/role")]
    [ProducesResponseType<UserInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserInfo>> SetRole(int id, SetRoleRequest request, CancellationToken cancellationToken) =>
        Ok(await users.SetRoleAsync(id, request.Role, cancellationToken));

    /// <summary>Deletes an account. Not your own, and not the last admin.</summary>
    /// <param name="id">The account's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [Authorize(Policy = Policies.Administrator)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await users.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
