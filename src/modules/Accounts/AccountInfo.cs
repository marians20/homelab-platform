using System.ComponentModel.DataAnnotations;

namespace Accounts;

/// <summary>The signed-in account.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Email">Its email; <c>null</c> for a provider login that gave none.</param>
/// <param name="DisplayName">The name shown in the app.</param>
/// <param name="Role">Admin, User or Guest; <c>null</c> while an admin has not approved the account.</param>
/// <param name="Logins">How it signs in: <c>Local</c> (a password) and the providers, e.g. <c>Google</c>.</param>
public sealed record AccountInfo(int Id, string? Email, string DisplayName, string? Role, IReadOnlyList<string> Logins);

/// <summary>An account, as an admin manages it.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Email">Its email, if known.</param>
/// <param name="DisplayName">The name shown in the app.</param>
/// <param name="Role">Admin, User or Guest; <c>null</c> while it waits for approval.</param>
/// <param name="Logins">How it signs in: <c>Local</c> and the providers.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="LastLoginAt">When it last signed in, if ever.</param>
public sealed record UserInfo(
    int Id,
    string? Email,
    string DisplayName,
    string? Role,
    IReadOnlyList<string> Logins,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

/// <summary>A new account with a password. It waits for an admin's approval.</summary>
/// <param name="Email">The email it signs in with.</param>
/// <param name="Password">At least 10 characters.</param>
/// <param name="DisplayName">The name shown in the app.</param>
public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128)] string Password,
    [Required, StringLength(64, MinimumLength = 1)] string DisplayName);

/// <summary>A sign-in with email and password.</summary>
/// <param name="Email">The account's email.</param>
/// <param name="Password">Its password.</param>
public sealed record LoginRequest([Required] string Email, [Required] string Password);

/// <summary>A provider people can sign in with.</summary>
/// <param name="Name">The name used in the sign-in address: <c>Google</c>, <c>GitHub</c> or <c>Facebook</c>.</param>
/// <param name="DisplayName">The name to show.</param>
public sealed record ExternalProvider(string Name, string DisplayName);

/// <summary>A new role for an account.</summary>
/// <param name="Role">Admin, User or Guest; <c>null</c> to send the account back to waiting for approval.</param>
public sealed record SetRoleRequest(string? Role);
