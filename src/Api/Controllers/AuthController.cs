using Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Signing in and out: with an email and a password, or with Google, GitHub or Facebook. Open to anybody, the whole
/// point being to get a sign-in cookie. A new account waits for an admin's approval.
/// </summary>
[ApiController]
[Route("api/v1/auth")]
public class AuthController(IAccounts accounts) : ControllerBase
{
    /// <summary>The signed-in account; 401 when nobody is signed in. A pending account has no role.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    [AllowAnonymous]
    [HttpGet("me")]
    [ProducesResponseType<AccountInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AccountInfo>> Me(CancellationToken cancellationToken) =>
        await accounts.GetCurrentAsync(cancellationToken) is { } account ? Ok(account) : Unauthorized();

    /// <summary>The providers people can sign in with; only those set up on this server.</summary>
    [AllowAnonymous]
    [HttpGet("providers")]
    [ProducesResponseType<IReadOnlyList<ExternalProvider>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExternalProvider>>> Providers() => Ok(await accounts.GetProvidersAsync());

    /// <summary>Creates an account with a password and signs it in. It sees nothing until an admin approves it.</summary>
    /// <param name="request">The email, a password of at least 10 characters, and the name to show.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<AccountInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AccountInfo>> Register(RegisterRequest request, CancellationToken cancellationToken) =>
        Ok(await accounts.RegisterAsync(request, cancellationToken));

    /// <summary>Signs in with an email and a password.</summary>
    /// <param name="request">The email and password.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<AccountInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AccountInfo>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        Ok(await accounts.LoginAsync(request, cancellationToken));

    /// <summary>Signs out.</summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await accounts.LogoutAsync();
        return NoContent();
    }

    /// <summary>
    /// Starts a sign-in with a provider: a page the browser navigates to, not a call. It ends back at
    /// <paramref name="returnUrl"/>, with <c>loginError</c> added when it failed. With <paramref name="link"/> and
    /// someone signed in, the provider is connected to that account instead.
    /// </summary>
    /// <param name="provider"><c>Google</c>, <c>GitHub</c> or <c>Facebook</c>.</param>
    /// <param name="returnUrl">A path, or an address on this site or the dev server.</param>
    /// <param name="link">Whether to connect the provider to the signed-in account.</param>
    [AllowAnonymous]
    [HttpGet("external/{provider}")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> External(string provider, [FromQuery] string returnUrl = "/", [FromQuery] bool link = false)
    {
        var properties = await accounts.StartExternalLoginAsync(provider, returnUrl, link);
        return Challenge(properties, properties.Items["LoginProvider"]!);
    }

    /// <summary>Where a provider's sign-in ends: signs in, then sends the browser back where it started.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    [AllowAnonymous]
    [HttpGet("external/callback")]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> ExternalCallback(CancellationToken cancellationToken) =>
        Redirect(await accounts.CompleteExternalLoginAsync(cancellationToken));
}
