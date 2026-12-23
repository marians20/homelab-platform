using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace Accounts.Tests;

/// <summary>
/// A browser without the HTTP server: each request gets a scope and an HTTP context carrying the cookies the earlier
/// requests set, and is signed in from the sign-in cookie, as the authentication middleware would.
/// </summary>
public sealed class Browser(IServiceProvider root)
{
    private readonly Dictionary<string, string> _cookies = [];

    /// <summary>Gets a value indicating whether the browser holds the sign-in cookie.</summary>
    public bool HasSignInCookie => _cookies.Keys.Any(k => k.StartsWith("homelab.auth", StringComparison.Ordinal));

    /// <summary>Runs one request.</summary>
    /// <typeparam name="T">What the request returns.</typeparam>
    public async Task<T> SendAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = root.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("homelab.local");
        context.Request.Headers.Cookie = string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}"));
        var accessor = root.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = context;
        try
        {
            var signedIn = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
            context.User = signedIn.Principal ?? new ClaimsPrincipal(new ClaimsIdentity());
            return await action(scope.ServiceProvider);
        }
        finally
        {
            Keep(context.Response.Headers.SetCookie);
            accessor.HttpContext = null;
        }
    }

    /// <summary>Runs one request with the account services.</summary>
    /// <typeparam name="T">What the request returns.</typeparam>
    public Task<T> AccountsAsync<T>(Func<IAccounts, Task<T>> action) => SendAsync(s => action(s.GetRequiredService<IAccounts>()));

    /// <summary>Runs one request with the user administration.</summary>
    /// <typeparam name="T">What the request returns.</typeparam>
    public Task<T> AdminAsync<T>(Func<IUserAdministration, Task<T>> action) =>
        SendAsync(s => action(s.GetRequiredService<IUserAdministration>()));

    /// <summary>Plays the provider's part: comes back from it with the given account, as its handler would.</summary>
    public Task ReturnFromProviderAsync(AuthenticationProperties properties, string key, string? email, string name) =>
        SendAsync<bool>(async services =>
        {
            Claim[] claims = [new(ClaimTypes.NameIdentifier, key), new(ClaimTypes.Name, name), .. email is null ? [] : new[] { new Claim(ClaimTypes.Email, email) }];
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, properties.Items["LoginProvider"]));
            var context = services.GetRequiredService<IHttpContextAccessor>().HttpContext!;
            await context.SignInAsync(IdentityConstants.ExternalScheme, principal, properties);
            return true;
        });

    private void Keep(IEnumerable<string?> setCookies)
    {
        foreach (var cookie in SetCookieHeaderValue.ParseList(setCookies.OfType<string>().ToList()))
        {
            if (cookie.Expires is { } expires && expires < DateTimeOffset.UtcNow)
            {
                _cookies.Remove(cookie.Name.Value!);
            }
            else
            {
                _cookies[cookie.Name.Value!] = cookie.Value.Value!;
            }
        }
    }
}
