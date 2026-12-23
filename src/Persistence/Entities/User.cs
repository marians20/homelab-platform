using Microsoft.AspNetCore.Identity;

namespace Persistence.Entities;

/// <summary>
/// A person who can sign in, with a password, a Google, GitHub or Facebook login, or both. Until an admin gives it a
/// <see cref="Role"/> the account is pending and may see nothing.
/// </summary>
public sealed class User : IdentityUser<int>
{
    /// <summary>Gets or sets the name shown in the app, e.g. <c>Marian</c>.</summary>
    public required string DisplayName { get; set; }

    /// <summary>Gets or sets when the account was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets when the person last signed in, if ever.</summary>
    public DateTimeOffset? LastLoginAt { get; set; }
}
