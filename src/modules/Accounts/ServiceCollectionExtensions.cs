using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Persistence;
using Persistence.Entities;

namespace Accounts;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers sign-in with a password (ASP.NET Core Identity, in the platform's database) and with the providers
    /// whose id and secret are set in the <c>Accounts</c> section; a cookie that answers 401 and 403 instead of
    /// redirecting; the <see cref="Policies"/>; <see cref="IAccounts"/>, <see cref="IUserAdministration"/>, and the
    /// startup step that creates the first admin. Needs <c>AddPersistence</c>, called before.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddAccounts(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(AccountsOptions.SectionName).Get<AccountsOptions>() ?? new AccountsOptions();
        services.AddOptions<AccountsOptions>().BindConfiguration(AccountsOptions.SectionName);
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();

        var authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        authentication.AddIdentityCookies();
        AddProviders(authentication, options);

        services.AddIdentityCore<User>(identity =>
            {
                // Length over complexity. Emails are kept unique by the services: a provider login may have none.
                identity.Password.RequiredLength = 10;
                identity.Password.RequireDigit = false;
                identity.Password.RequireLowercase = false;
                identity.Password.RequireUppercase = false;
                identity.Password.RequireNonAlphanumeric = false;
                identity.Lockout.MaxFailedAccessAttempts = 5;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                identity.User.AllowedUserNameCharacters = string.Empty;
            })
            .AddRoles<Role>()
            .AddEntityFrameworkStores<HomelabDbContext>()
            .AddSignInManager();

        services.ConfigureApplicationCookie(cookie =>
        {
            cookie.Cookie.Name = "homelab.auth";
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            cookie.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            cookie.ExpireTimeSpan = TimeSpan.FromDays(30);
            cookie.SlidingExpiration = true;

            // An Api: say 401 or 403, never redirect to a login page.
            cookie.Events.OnRedirectToLogin = context => Status(context, StatusCodes.Status401Unauthorized);
            cookie.Events.OnRedirectToAccessDenied = context => Status(context, StatusCodes.Status403Forbidden);
        });

        // A role changed or an account deleted by an admin applies within a minute.
        services.Configure<SecurityStampValidatorOptions>(validator => validator.ValidationInterval = TimeSpan.FromMinutes(1));

        services.AddDataProtection().SetApplicationName("homelab-platform").PersistKeysToDbContext<HomelabDbContext>();
        services.AddAuthorization(Policies.Add);

        services.TryAddScoped<IAccounts, AccountService>();
        services.TryAddScoped<IUserAdministration, UserAdministration>();
        services.AddHostedService<AdminBootstrapper>();
        return services;
    }

    private static Task Status(RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    /// <summary>
    /// The providers that are set up. Their callbacks are under <c>/api/</c>, which the frontend's nginx passes to the
    /// Api; the correlation cookie is Lax so it also works over plain http on the LAN.
    /// </summary>
    private static void AddProviders(AuthenticationBuilder authentication, AccountsOptions options)
    {
        void Common(OAuthOptions o, ExternalProviderOptions provider, string name)
        {
            o.ClientId = provider.ClientId!;
            o.ClientSecret = provider.ClientSecret!;
            o.CallbackPath = $"/api/v1/auth/signin-{name}";
            o.SignInScheme = IdentityConstants.ExternalScheme;
            o.CorrelationCookie.SameSite = SameSiteMode.Lax;
        }

        if (options.Google.IsConfigured)
        {
            authentication.AddGoogle(o => Common(o, options.Google, "google"));
        }

        if (options.GitHub.IsConfigured)
        {
            authentication.AddGitHub(o =>
            {
                Common(o, options.GitHub, "github");
                o.Scope.Add("user:email");
            });
        }

        if (options.Facebook.IsConfigured)
        {
            authentication.AddFacebook(o => Common(o, options.Facebook, "facebook"));
        }
    }
}
