using Microsoft.AspNetCore.Authentication;

namespace Accounts;

/// <summary>
/// Signing in and out, for the current HTTP request: with an email and a password, or with Google, GitHub or
/// Facebook. A new account waits for an admin's approval: it has no role until then.
/// </summary>
public interface IAccounts
{
    /// <summary>Lists the providers that are set up, in a stable order.</summary>
    /// <returns>The providers.</returns>
    Task<IReadOnlyList<ExternalProvider>> GetProvidersAsync();

    /// <summary>
    /// Reads the signed-in account, or <c>null</c> when nobody is signed in. When an admin changed the account's role
    /// since the sign-in, the cookie is renewed, so the new role applies to the next request.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The account, or <c>null</c>.</returns>
    Task<AccountInfo?> GetCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates an account with a password, waiting for approval, and signs it in.</summary>
    /// <param name="request">The email, password and name.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The new account.</returns>
    /// <exception cref="ErrorReporting.ValidationException">The email is taken or the password is refused.</exception>
    Task<AccountInfo> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <summary>Signs in with an email and a password. Five wrong passwords lock the account for 15 minutes.</summary>
    /// <param name="request">The email and password.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The account.</returns>
    /// <exception cref="ErrorReporting.UnauthorizedException">Wrong email or password, or the account is locked.</exception>
    Task<AccountInfo> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>Signs out.</summary>
    /// <returns>A task that completes when the cookie is removed.</returns>
    Task LogoutAsync();

    /// <summary>
    /// Prepares a sign-in with a provider: the caller challenges <paramref name="provider"/> with the result. With
    /// <paramref name="link"/> and someone signed in, the provider's login is added to that account instead.
    /// </summary>
    /// <param name="provider">The provider's name, e.g. <c>Google</c>.</param>
    /// <param name="returnUrl">Where the browser goes afterwards: a path, or an address on an allowed origin.</param>
    /// <param name="link">Whether to connect the provider to the signed-in account.</param>
    /// <returns>The properties of the challenge.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">The provider is not set up.</exception>
    /// <exception cref="ErrorReporting.ValidationException">The return address is not allowed.</exception>
    Task<AuthenticationProperties> StartExternalLoginAsync(string provider, string returnUrl, bool link);

    /// <summary>
    /// Finishes a provider sign-in, once the provider sent the browser back: signs in the account with that login,
    /// creates one waiting for approval, or connects the login to the signed-in account.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Where to send the browser: the return address, with <c>loginError</c> added when it failed.</returns>
    Task<string> CompleteExternalLoginAsync(CancellationToken cancellationToken = default);
}

/// <summary>The accounts, for an admin: who they are, their role, and removing them.</summary>
public interface IUserAdministration
{
    /// <summary>Lists every account, oldest first.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The accounts.</returns>
    Task<IReadOnlyList<UserInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Gives an account a role, or takes it away (<c>null</c>), which makes it wait for approval again.</summary>
    /// <param name="id">The account's id.</param>
    /// <param name="role">Admin, User, Guest or <c>null</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The account.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No account has that id.</exception>
    /// <exception cref="ErrorReporting.ValidationException">The role is unknown, the account is the caller's own, or it is the last admin.</exception>
    Task<UserInfo> SetRoleAsync(int id, string? role, CancellationToken cancellationToken = default);

    /// <summary>Deletes an account; it is signed out within a minute.</summary>
    /// <param name="id">The account's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when it is deleted.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No account has that id.</exception>
    /// <exception cref="ErrorReporting.ValidationException">The account is the caller's own, or it is the last admin.</exception>
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
