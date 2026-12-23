using System.Security.Claims;
using Accounts.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistence.Entities;

namespace Accounts;

internal sealed class AccountService(
    UserManager<User> users,
    SignInManager<User> signIn,
    IHttpContextAccessor http,
    IOptions<AccountsOptions> options,
    TimeProvider time,
    ILogger<AccountService> logger) : IAccounts
{
    /// <summary>The path the providers' handlers send the browser to once they are done.</summary>
    public const string CallbackPath = "/api/v1/auth/external/callback";

    private const string ReturnUrlItem = "returnUrl";

    private const string LinkUserItem = "linkUserId";

    private HttpContext Context => http.HttpContext ?? throw new InvalidOperationException("There is no HTTP request.");

    /// <inheritdoc />
    public async Task<IReadOnlyList<ExternalProvider>> GetProvidersAsync() =>
        (await signIn.GetExternalAuthenticationSchemesAsync())
            .Select(s => new ExternalProvider(s.Name, s.DisplayName ?? s.Name))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToList();

    /// <inheritdoc />
    public async Task<AccountInfo?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var principal = Context.User;
        if (principal.Identity?.IsAuthenticated != true || await users.GetUserAsync(principal) is not { } user)
        {
            return null;
        }

        var account = await ToInfoAsync(user);
        var signedInRole = principal.FindAll(ClaimTypes.Role).Select(c => c.Value).OrderBy(r => r, StringComparer.Ordinal).FirstOrDefault();
        if (signedInRole != account.Role)
        {
            await signIn.RefreshSignInAsync(user);
        }

        return account;
    }

    /// <inheritdoc />
    public async Task<AccountInfo> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null)
        {
            Throw.EmailTaken(email);
        }

        var now = time.GetUtcNow();
        var user = new User { UserName = email, Email = email, DisplayName = request.DisplayName.Trim(), CreatedAt = now, LastLoginAt = now };
        Check(await users.CreateAsync(user, request.Password));
        await signIn.SignInAsync(user, isPersistent: true);

        logger.AccountCreated(user.Id, user.DisplayName, "Local");
        return await ToInfoAsync(user);
    }

    /// <inheritdoc />
    public async Task<AccountInfo> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim()) ?? Throw.WrongCredentials<User>();
        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            logger.LockedOut(user.Id);
            return Throw.LockedOut<AccountInfo>();
        }

        if (!result.Succeeded)
        {
            return Throw.WrongCredentials<AccountInfo>();
        }

        await TouchAsync(user);
        logger.SignedIn(user.Id, "Local");
        return await ToInfoAsync(user);
    }

    /// <inheritdoc />
    public Task LogoutAsync() => signIn.SignOutAsync();

    /// <inheritdoc />
    public async Task<AuthenticationProperties> StartExternalLoginAsync(string provider, string returnUrl, bool link)
    {
        var scheme = (await signIn.GetExternalAuthenticationSchemesAsync())
            .FirstOrDefault(s => string.Equals(s.Name, provider, StringComparison.OrdinalIgnoreCase));
        if (scheme is null)
        {
            Throw.UnknownProvider(provider);
        }

        if (!IsAllowedReturnUrl(returnUrl))
        {
            Throw.ReturnUrlNotAllowed(returnUrl);
        }

        var properties = signIn.ConfigureExternalAuthenticationProperties(scheme.Name, CallbackPath);
        properties.Items[ReturnUrlItem] = returnUrl;
        if (link && users.GetUserId(Context.User) is { } userId)
        {
            properties.Items[LinkUserItem] = userId;
        }

        return properties;
    }

    /// <inheritdoc />
    public async Task<string> CompleteExternalLoginAsync(CancellationToken cancellationToken = default)
    {
        var external = await Context.AuthenticateAsync(IdentityConstants.ExternalScheme);
        var returnUrl = external.Properties?.GetString(ReturnUrlItem) is { } url && IsAllowedReturnUrl(url) ? url : "/";
        var info = await signIn.GetExternalLoginInfoAsync();
        await Context.SignOutAsync(IdentityConstants.ExternalScheme);
        if (info is null)
        {
            return Failed(returnUrl, Error.ExternalLoginFailed.Format("the provider"));
        }

        var provider = info.ProviderDisplayName ?? info.LoginProvider;
        var existing = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);

        if (external.Properties?.GetString(LinkUserItem) is { } linkUserId)
        {
            return await LinkAsync(info, provider, existing, linkUserId, returnUrl);
        }

        if (existing is not null)
        {
            if (await users.IsLockedOutAsync(existing))
            {
                return Failed(returnUrl, Error.LockedOut.Format());
            }

            await signIn.SignInAsync(existing, isPersistent: true, info.LoginProvider);
            await TouchAsync(existing);
            logger.SignedIn(existing.Id, info.LoginProvider);
            return returnUrl;
        }

        // A new account. Never merged with one that has the same email: the provider may not have checked it.
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (email is not null && await users.FindByEmailAsync(email) is not null)
        {
            return Failed(returnUrl, Error.ExternalEmailTaken.Format(email, provider));
        }

        var name = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email ?? $"{provider} user";
        var now = time.GetUtcNow();
        var user = new User
        {
            UserName = $"{info.LoginProvider}:{info.ProviderKey}",
            Email = email,
            DisplayName = name.Length > 64 ? name[..64] : name,
            CreatedAt = now,
            LastLoginAt = now,
        };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded || !(await users.AddLoginAsync(user, info)).Succeeded)
        {
            return Failed(returnUrl, Error.ExternalLoginFailed.Format(provider));
        }

        await signIn.SignInAsync(user, isPersistent: true, info.LoginProvider);
        logger.AccountCreated(user.Id, user.DisplayName, info.LoginProvider);
        return returnUrl;
    }

    /// <summary>The account's role: its highest, should it ever have several.</summary>
    internal static async Task<string?> RoleOfAsync(UserManager<User> users, User user)
    {
        var roles = await users.GetRolesAsync(user);
        return Role.All.FirstOrDefault(roles.Contains);
    }

    /// <summary>How the account signs in: <c>Local</c> when it has a password, then its providers.</summary>
    internal static async Task<IReadOnlyList<string>> LoginsOfAsync(UserManager<User> users, User user)
    {
        var providers = (await users.GetLoginsAsync(user)).Select(l => l.LoginProvider).Order(StringComparer.Ordinal);
        return (user.PasswordHash is null ? providers : providers.Prepend("Local")).ToList();
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            Throw.AccountRejected(result.Errors.Select(e => e.Description));
        }
    }

    private static string Failed(string returnUrl, string message) => QueryHelpers.AddQueryString(returnUrl, "loginError", message);

    private async Task<string> LinkAsync(ExternalLoginInfo info, string provider, User? existing, string linkUserId, string returnUrl)
    {
        // The account that asked must still be the one signed in.
        if (users.GetUserId(Context.User) != linkUserId || await users.GetUserAsync(Context.User) is not { } user)
        {
            return Failed(returnUrl, Error.ExternalLoginFailed.Format(provider));
        }

        if (existing is not null)
        {
            return existing.Id == user.Id ? returnUrl : Failed(returnUrl, Error.ExternalLoginTaken.Format(provider));
        }

        if (!(await users.AddLoginAsync(user, info)).Succeeded)
        {
            return Failed(returnUrl, Error.ExternalLoginFailed.Format(provider));
        }

        logger.LoginConnected(user.Id, info.LoginProvider);
        return returnUrl;
    }

    private async Task TouchAsync(User user)
    {
        user.LastLoginAt = time.GetUtcNow();
        await users.UpdateAsync(user);
    }

    private async Task<AccountInfo> ToInfoAsync(User user) =>
        new(user.Id, user.Email, user.DisplayName, await RoleOfAsync(users, user), await LoginsOfAsync(users, user));

    /// <summary>A path on this site, or an address on this site's origin or an allowed one (the dev server).</summary>
    private bool IsAllowedReturnUrl(string url)
    {
        if (url.StartsWith('/'))
        {
            return !url.StartsWith("//", StringComparison.Ordinal) && !url.StartsWith("/\\", StringComparison.Ordinal);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        var origin = uri.GetLeftPart(UriPartial.Authority);
        var request = Context.Request;
        return string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase)
            || options.Value.ReturnOrigins.Any(o => string.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
    }
}
