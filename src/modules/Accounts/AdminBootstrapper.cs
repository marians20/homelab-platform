using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistence.Entities;

namespace Accounts;

/// <summary>
/// Makes sure there is an admin at startup: while no account has the Admin role, the account with
/// <c>Accounts:Admin:Email</c> gets it, created with <c>Accounts:Admin:Password</c> if it does not exist. Runs after
/// the migrations. Never changes an existing password, and does nothing once there is an admin.
/// </summary>
internal sealed class AdminBootstrapper(
    IServiceScopeFactory scopes,
    IOptions<AccountsOptions> options,
    TimeProvider time,
    ILogger<AdminBootstrapper> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        if ((await users.GetUsersInRoleAsync(Role.Admin)).Count > 0)
        {
            return;
        }

        var admin = options.Value.Admin;
        if (string.IsNullOrWhiteSpace(admin.Email))
        {
            logger.NoAdmin();
            return;
        }

        var email = admin.Email.Trim();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            if (string.IsNullOrEmpty(admin.Password))
            {
                logger.AdminNotCreated(email, "Accounts:Admin:Password is empty");
                return;
            }

            user = new User { UserName = email, Email = email, DisplayName = admin.DisplayName, CreatedAt = time.GetUtcNow() };
            var created = await users.CreateAsync(user, admin.Password);
            if (!created.Succeeded)
            {
                logger.AdminNotCreated(email, string.Join(" ", created.Errors.Select(e => e.Description)));
                return;
            }
        }

        await users.AddToRoleAsync(user, Role.Admin);
        logger.AdminBootstrapped(user.Id, email);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
