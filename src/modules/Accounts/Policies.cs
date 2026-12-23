using Microsoft.AspNetCore.Authorization;
using Persistence.Entities;

namespace Accounts;

/// <summary>
/// The authorization policies, the one place that says which role may do what. Endpoints name a policy; none checks
/// a role itself.
/// </summary>
public static class Policies
{
    /// <summary>Any approved account (Guest, User, Admin): look at the dashboard and the heating. The default.</summary>
    public const string Viewer = nameof(Viewer);

    /// <summary>User or Admin: run the house: temperatures, schedules, holds, heating on/off, switches.</summary>
    public const string Operator = nameof(Operator);

    /// <summary>Admin only: accounts, controller tuning, actuator kinds, discovery, configuration import.</summary>
    public const string Administrator = nameof(Administrator);

    /// <summary>
    /// Adds the policies, and makes <see cref="Viewer"/> the fallback: an endpoint without its own policy needs an
    /// approved account, and one that anybody may call says so with <c>[AllowAnonymous]</c>.
    /// </summary>
    /// <param name="options">The authorization options.</param>
    public static void Add(AuthorizationOptions options)
    {
        var viewer = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireRole(Role.Admin, Role.User, Role.Guest).Build();
        options.AddPolicy(Viewer, viewer);
        options.AddPolicy(Operator, policy => policy.RequireAuthenticatedUser().RequireRole(Role.Admin, Role.User));
        options.AddPolicy(Administrator, policy => policy.RequireAuthenticatedUser().RequireRole(Role.Admin));
        options.DefaultPolicy = viewer;
        options.FallbackPolicy = viewer;
    }
}
