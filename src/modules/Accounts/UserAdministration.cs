using Accounts.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Accounts;

internal sealed class UserAdministration(
    HomelabDbContext db,
    UserManager<User> users,
    IHttpContextAccessor http,
    ILogger<UserAdministration> logger) : IUserAdministration
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<UserInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        var accounts = await db.Users.AsNoTracking().OrderBy(u => u.CreatedAt).ThenBy(u => u.Id).ToListAsync(cancellationToken);
        var roles = await db.UserRoles
            .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
            .ToListAsync(cancellationToken);
        var logins = await db.UserLogins.Select(l => new { l.UserId, l.LoginProvider }).ToListAsync(cancellationToken);

        return accounts
            .Select(u => new UserInfo(
                u.Id,
                u.Email,
                u.DisplayName,
                Role.All.FirstOrDefault(r => roles.Any(x => x.UserId == u.Id && x.Name == r)),
                logins
                    .Where(l => l.UserId == u.Id)
                    .Select(l => l.LoginProvider)
                    .Order(StringComparer.Ordinal)
                    .Prepend(u.PasswordHash is null ? null : "Local")
                    .OfType<string>()
                    .ToList(),
                u.CreatedAt,
                u.LastLoginAt))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<UserInfo> SetRoleAsync(int id, string? role, CancellationToken cancellationToken = default)
    {
        var name = role is null ? null : Role.All.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
        if (role is not null && name is null)
        {
            Throw.UnknownRole(role);
        }

        var user = await FindOtherAsync(id);
        var current = await users.GetRolesAsync(user);
        if (current.Contains(Role.Admin) && name != Role.Admin)
        {
            await CheckNotLastAdminAsync(user);
        }

        Check(await users.RemoveFromRolesAsync(user, current));
        if (name is not null)
        {
            Check(await users.AddToRoleAsync(user, name));
        }

        logger.RoleChanged(user.Id, user.DisplayName, name ?? "none (waiting for approval)");
        return new UserInfo(
            user.Id,
            user.Email,
            user.DisplayName,
            name,
            await AccountService.LoginsOfAsync(users, user),
            user.CreatedAt,
            user.LastLoginAt);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await FindOtherAsync(id);
        if (await users.IsInRoleAsync(user, Role.Admin))
        {
            await CheckNotLastAdminAsync(user);
        }

        Check(await users.DeleteAsync(user));
        logger.AccountDeleted(user.Id, user.DisplayName);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            Throw.AccountRejected(result.Errors.Select(e => e.Description));
        }
    }

    /// <summary>The account, refused when it is the caller's own: an admin must not lock themselves out.</summary>
    private async Task<User> FindOtherAsync(int id)
    {
        if (http.HttpContext is { } context && users.GetUserId(context.User) == id.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            Throw.OwnAccount();
        }

        return await users.FindByIdAsync(id.ToString(System.Globalization.CultureInfo.InvariantCulture)) ?? Throw.UserNotFound<User>(id);
    }

    private async Task CheckNotLastAdminAsync(User user)
    {
        if ((await users.GetUsersInRoleAsync(Role.Admin)).Count <= 1)
        {
            Throw.LastAdmin(user.DisplayName);
        }
    }
}
