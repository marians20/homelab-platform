using Accounts;
using ErrorReporting;
using Microsoft.AspNetCore.Authentication;
using AccountError = Accounts.Errors.Error;

namespace Api.Tests;

/// <summary>Sign-in as the test sets it; records what it was asked.</summary>
public sealed class FakeAccounts : IAccounts
{
    public AccountInfo? Current { get; set; }

    public List<ExternalProvider> Providers { get; } = [];

    public List<RegisterRequest> Registered { get; } = [];

    public List<LoginRequest> LoggedIn { get; } = [];

    public int LoggedOut { get; private set; }

    public Task<IReadOnlyList<ExternalProvider>> GetProvidersAsync() => Task.FromResult<IReadOnlyList<ExternalProvider>>(Providers);

    public Task<AccountInfo?> GetCurrentAsync(CancellationToken cancellationToken = default) => Task.FromResult(Current);

    public Task<AccountInfo> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        Registered.Add(request);
        Current = new AccountInfo(7, request.Email, request.DisplayName, null, ["Local"]);
        return Task.FromResult(Current);
    }

    public Task<AccountInfo> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        LoggedIn.Add(request);
        return request.Password == "right password"
            ? Task.FromResult(new AccountInfo(7, request.Email, "Ana", "User", ["Local"]))
            : throw new UnauthorizedException(AccountError.WrongCredentials.Code, AccountError.WrongCredentials.Format());
    }

    public Task LogoutAsync()
    {
        LoggedOut++;
        return Task.CompletedTask;
    }

    public Task<AuthenticationProperties> StartExternalLoginAsync(string provider, string returnUrl, bool link) =>
        throw new NotFoundException(AccountError.UnknownProvider.Code, AccountError.UnknownProvider.Format(provider));

    public Task<string> CompleteExternalLoginAsync(CancellationToken cancellationToken = default) => Task.FromResult("/heating");
}

/// <summary>Accounts kept in a list.</summary>
public sealed class FakeUserAdministration : IUserAdministration
{
    public static readonly DateTimeOffset Created = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public List<UserInfo> Items { get; } = [];

    public Task<IReadOnlyList<UserInfo>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UserInfo>>(Items);

    public Task<UserInfo> SetRoleAsync(int id, string? role, CancellationToken cancellationToken = default)
    {
        var index = Items.FindIndex(u => u.Id == id);
        if (index < 0)
        {
            throw new NotFoundException(AccountError.UserNotFound.Code, AccountError.UserNotFound.Format(id));
        }

        Items[index] = Items[index] with { Role = role };
        return Task.FromResult(Items[index]);
    }

    public Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        Items.RemoveAll(u => u.Id == id);
        return Task.CompletedTask;
    }
}
