namespace Accounts;

/// <summary>Sign-in settings, bound to the <c>Accounts</c> section.</summary>
public sealed class AccountsOptions
{
    public const string SectionName = "Accounts";

    /// <summary>Gets or sets the admin created at startup when there is none.</summary>
    public BootstrapAdminOptions Admin { get; set; } = new();

    /// <summary>Gets or sets the Google sign-in app; off while its id or secret is empty.</summary>
    public ExternalProviderOptions Google { get; set; } = new();

    /// <summary>Gets or sets the GitHub OAuth app; off while its id or secret is empty.</summary>
    public ExternalProviderOptions GitHub { get; set; } = new();

    /// <summary>Gets or sets the Facebook app; off while its id or secret is empty.</summary>
    public ExternalProviderOptions Facebook { get; set; } = new();

    /// <summary>
    /// Gets or sets the origins, besides the Api's own, that a provider sign-in may send the browser back to, e.g. the
    /// Vite dev server <c>http://localhost:5173</c>.
    /// </summary>
    public IReadOnlyList<string> ReturnOrigins { get; set; } = [];
}

/// <summary>The first admin: created, or given the Admin role, at startup while no account is an admin.</summary>
public sealed class BootstrapAdminOptions
{
    /// <summary>Gets or sets the email the admin signs in with; empty to create no admin.</summary>
    public string? Email { get; set; }

    /// <summary>Gets or sets the password of a newly created admin. Not used when the account exists already.</summary>
    public string? Password { get; set; }

    /// <summary>Gets or sets the name shown in the app.</summary>
    public string DisplayName { get; set; } = "Admin";
}

/// <summary>An OAuth app registered with Google, GitHub or Facebook.</summary>
public sealed class ExternalProviderOptions
{
    /// <summary>Gets or sets the client id (Facebook: the app id).</summary>
    public string? ClientId { get; set; }

    /// <summary>Gets or sets the client secret (Facebook: the app secret).</summary>
    public string? ClientSecret { get; set; }

    /// <summary>Gets a value indicating whether both the id and the secret are set.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
