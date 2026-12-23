using ErrorReporting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Persistence.Entities;
using AccountError = Accounts.Errors.Error;

namespace Accounts.Tests;

public sealed class AccountsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Password = "long enough password";

    [Fact]
    public async Task Registering_creates_an_account_that_waits_for_approval_and_signs_it_in()
    {
        await using var services = await postgres.CreateAsync();
        var browser = new Browser(services);

        var created = await browser.AccountsAsync(a => a.RegisterAsync(new RegisterRequest(" ana@home.lan ", Password, " Ana ")));
        var current = await browser.AccountsAsync(a => a.GetCurrentAsync());

        Assert.Equal((created.Id, "ana@home.lan", "Ana", (string?)null), (current!.Id, created.Email, created.DisplayName, created.Role));
        Assert.Equal(["Local"], created.Logins);
        Assert.True(browser.HasSignInCookie);
        Assert.Equal(created.Id, current!.Id);
        Assert.Null(current.Role);
    }

    [Fact]
    public async Task A_taken_email_or_a_short_password_is_refused()
    {
        await using var services = await postgres.CreateAsync();
        var browser = new Browser(services);
        await browser.AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));

        var taken = await Assert.ThrowsAsync<ValidationException>(() =>
            new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Other"))));
        var weak = await Assert.ThrowsAsync<ValidationException>(() =>
            new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest("bob@home.lan", "short", "Bob"))));

        Assert.Equal(AccountError.EmailTaken.Code, taken.Code);
        Assert.Equal(AccountError.AccountRejected.Code, weak.Code);
    }

    [Fact]
    public async Task Signing_in_needs_the_right_password_and_five_wrong_ones_lock_the_account()
    {
        await using var services = await postgres.CreateAsync();
        await new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));
        var browser = new Browser(services);

        var signedIn = await browser.AccountsAsync(a => a.LoginAsync(new LoginRequest("ana@home.lan", Password)));
        var unknown = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest("nobody@home.lan", Password))));
        var wrong = new List<UnauthorizedException>();
        for (var i = 0; i < 6; i++)
        {
            wrong.Add(await Assert.ThrowsAsync<UnauthorizedException>(() =>
                new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest("ana@home.lan", "wrong password")))));
        }

        var afterLock = await Assert.ThrowsAsync<UnauthorizedException>(() =>
            new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest("ana@home.lan", Password))));

        Assert.Equal("Ana", signedIn.DisplayName);
        Assert.True(browser.HasSignInCookie);
        Assert.Equal(AccountError.WrongCredentials.Code, unknown.Code);
        Assert.Equal(AccountError.WrongCredentials.Code, wrong[0].Code);
        Assert.Equal(AccountError.LockedOut.Code, wrong[4].Code);
        Assert.Equal(AccountError.LockedOut.Code, afterLock.Code);
    }

    [Fact]
    public async Task Nobody_is_signed_in_until_they_sign_in_and_after_they_sign_out()
    {
        await using var services = await postgres.CreateAsync();
        var browser = new Browser(services);

        var before = await browser.AccountsAsync(a => a.GetCurrentAsync());
        await browser.AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));
        await browser.AccountsAsync(async a =>
        {
            await a.LogoutAsync();
            return true;
        });
        var after = await browser.AccountsAsync(a => a.GetCurrentAsync());

        Assert.Null(before);
        Assert.Null(after);
        Assert.False(browser.HasSignInCookie);
    }

    [Fact]
    public async Task The_configured_admin_is_created_once_and_can_sign_in()
    {
        await using var services = await postgres.CreateAsync();

        await PostgresFixture.BootstrapAdminAsync(services);
        await PostgresFixture.BootstrapAdminAsync(services);
        var admin = await new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest(PostgresFixture.AdminEmail, PostgresFixture.AdminPassword)));

        var accounts = await (await AdminBrowserAsync(services)).AdminAsync(u => u.ListAsync());

        Assert.Equal(Role.Admin, admin.Role);
        Assert.Equal("Admin", admin.DisplayName);
        Assert.Single(accounts);
    }

    [Fact]
    public async Task An_existing_account_with_the_admin_email_is_made_admin_and_keeps_its_password()
    {
        await using var services = await postgres.CreateAsync();
        await new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest(PostgresFixture.AdminEmail, Password, "Marian")));

        await PostgresFixture.BootstrapAdminAsync(services);
        var admin = await new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest(PostgresFixture.AdminEmail, Password)));

        Assert.Equal((Role.Admin, "Marian"), (admin.Role, admin.DisplayName));
    }

    [Fact]
    public async Task Without_an_admin_email_no_admin_is_created()
    {
        await using var services = await postgres.CreateAsync(withAdmin: false);

        await PostgresFixture.BootstrapAdminAsync(services);

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest(PostgresFixture.AdminEmail, PostgresFixture.AdminPassword))));
    }

    [Fact]
    public async Task An_admin_approves_an_account_and_its_role_applies_from_its_next_request()
    {
        await using var services = await postgres.CreateAsync();
        var admin = await AdminBrowserAsync(services);
        var ana = new Browser(services);
        var pending = await ana.AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));

        var listed = await admin.AdminAsync(u => u.ListAsync());
        var approved = await admin.AdminAsync(u => u.SetRoleAsync(pending.Id, "user"));
        var current = await ana.AccountsAsync(a => a.GetCurrentAsync());
        var isUser = await ana.SendAsync(s => Task.FromResult(s.GetRequiredService<IHttpContextAccessor>().HttpContext!.User.IsInRole(Role.User)));

        Assert.Equal([(Role.Admin, "Admin"), (null, "Ana")], listed.Select(u => (u.Role, u.DisplayName)));
        Assert.Equal(["Local"], listed[1].Logins);
        Assert.Equal(Role.User, approved.Role);
        Assert.Equal(Role.User, current!.Role);
        Assert.True(isUser);
    }

    [Fact]
    public async Task An_admin_cannot_change_or_delete_their_own_account_or_set_an_unknown_role()
    {
        await using var services = await postgres.CreateAsync();
        var admin = await AdminBrowserAsync(services);
        var me = (await admin.AccountsAsync(a => a.GetCurrentAsync()))!;
        var ana = await new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));

        var demote = await Assert.ThrowsAsync<ValidationException>(() => admin.AdminAsync(u => u.SetRoleAsync(me.Id, Role.Guest)));
        var delete = await Assert.ThrowsAsync<ValidationException>(() => admin.AdminAsync(async u =>
        {
            await u.DeleteAsync(me.Id);
            return true;
        }));
        var unknown = await Assert.ThrowsAsync<ValidationException>(() => admin.AdminAsync(u => u.SetRoleAsync(ana.Id, "Owner")));
        var missing = await Assert.ThrowsAsync<NotFoundException>(() => admin.AdminAsync(u => u.SetRoleAsync(9999, Role.Guest)));

        Assert.Equal(AccountError.OwnAccount.Code, demote.Code);
        Assert.Equal(AccountError.OwnAccount.Code, delete.Code);
        Assert.Equal(AccountError.UnknownRole.Code, unknown.Code);
        Assert.Equal(AccountError.UserNotFound.Code, missing.Code);
    }

    [Fact]
    public async Task The_last_admin_cannot_be_demoted_or_deleted_by_another_account()
    {
        await using var services = await postgres.CreateAsync();
        var admin = await AdminBrowserAsync(services);
        var adminId = (await admin.AccountsAsync(a => a.GetCurrentAsync()))!.Id;

        // Who may call this is the Api's business; the rule holds whoever asks.
        var other = new Browser(services);
        await other.AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));
        var demote = await Assert.ThrowsAsync<ValidationException>(() => other.AdminAsync(u => u.SetRoleAsync(adminId, Role.User)));
        var delete = await Assert.ThrowsAsync<ValidationException>(() => other.AdminAsync(async u =>
        {
            await u.DeleteAsync(adminId);
            return true;
        }));

        Assert.Equal(AccountError.LastAdmin.Code, demote.Code);
        Assert.Equal(AccountError.LastAdmin.Code, delete.Code);
        Assert.Equal(Role.Admin, (await admin.AccountsAsync(a => a.GetCurrentAsync()))!.Role);
    }

    [Fact]
    public async Task A_deleted_account_cannot_sign_in()
    {
        await using var services = await postgres.CreateAsync();
        var admin = await AdminBrowserAsync(services);
        var ana = await new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@home.lan", Password, "Ana")));

        await admin.AdminAsync(async u =>
        {
            await u.DeleteAsync(ana.Id);
            return true;
        });

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            new Browser(services).AccountsAsync(a => a.LoginAsync(new LoginRequest("ana@home.lan", Password))));
        Assert.Single(await admin.AdminAsync(u => u.ListAsync()));
    }

    [Fact]
    public async Task Only_the_providers_that_are_set_up_are_offered()
    {
        await using var services = await postgres.CreateAsync();

        var providers = await new Browser(services).AccountsAsync(a => a.GetProvidersAsync());

        Assert.Equal([new ExternalProvider("Google", "Google")], providers);
    }

    [Fact]
    public async Task A_first_provider_sign_in_creates_an_account_waiting_for_approval_and_the_next_signs_it_in()
    {
        await using var services = await postgres.CreateAsync();
        var browser = new Browser(services);

        var url = await SignInWithGoogleAsync(browser, "g-1", "ana@gmail.com", "/heating");
        var created = await browser.AccountsAsync(a => a.GetCurrentAsync());
        var again = new Browser(services);
        await SignInWithGoogleAsync(again, "g-1", "ana@gmail.com", $"{PostgresFixture.DevServer}/");
        var signedIn = await again.AccountsAsync(a => a.GetCurrentAsync());

        Assert.Equal("/heating", url);
        Assert.Equal(("ana@gmail.com", "Ana G", (string?)null), (created!.Email, created.DisplayName, created.Role));
        Assert.Equal(["Google"], created.Logins);
        Assert.Equal(created.Id, signedIn!.Id);
    }

    [Fact]
    public async Task A_provider_sign_in_with_the_email_of_another_account_is_refused_not_merged()
    {
        await using var services = await postgres.CreateAsync();
        await new Browser(services).AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@gmail.com", Password, "Ana")));
        var browser = new Browser(services);

        var url = await SignInWithGoogleAsync(browser, "g-1", "ana@gmail.com", "/");

        Assert.StartsWith("/?loginError=", url, StringComparison.Ordinal);
        Assert.Contains("connect", Uri.UnescapeDataString(url), StringComparison.Ordinal);
        Assert.Null(await browser.AccountsAsync(a => a.GetCurrentAsync()));
    }

    [Fact]
    public async Task A_signed_in_account_connects_a_provider_and_then_signs_in_with_it()
    {
        await using var services = await postgres.CreateAsync();
        var browser = new Browser(services);
        var ana = await browser.AccountsAsync(a => a.RegisterAsync(new RegisterRequest("ana@gmail.com", Password, "Ana")));

        var url = await SignInWithGoogleAsync(browser, "g-1", "ana@gmail.com", "/", link: true);
        var linked = await browser.AccountsAsync(a => a.GetCurrentAsync());
        var viaGoogle = new Browser(services);
        await SignInWithGoogleAsync(viaGoogle, "g-1", "ana@gmail.com", "/");

        Assert.Equal("/", url);
        Assert.Equal(["Local", "Google"], linked!.Logins);
        Assert.Equal(ana.Id, (await viaGoogle.AccountsAsync(a => a.GetCurrentAsync()))!.Id);
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("javascript:alert(1)")]
    public async Task A_provider_sign_in_never_returns_to_another_site(string returnUrl)
    {
        await using var services = await postgres.CreateAsync();

        var refused = await Assert.ThrowsAsync<ValidationException>(() =>
            new Browser(services).AccountsAsync(a => a.StartExternalLoginAsync("Google", returnUrl, false)));

        Assert.Equal(AccountError.ReturnUrlNotAllowed.Code, refused.Code);
    }

    [Fact]
    public async Task A_provider_that_is_not_set_up_is_not_found()
    {
        await using var services = await postgres.CreateAsync();

        var missing = await Assert.ThrowsAsync<NotFoundException>(() =>
            new Browser(services).AccountsAsync(a => a.StartExternalLoginAsync("Facebook", "/", false)));

        Assert.Equal(AccountError.UnknownProvider.Code, missing.Code);
    }

    /// <summary>A browser signed in as the configured admin.</summary>
    private static async Task<Browser> AdminBrowserAsync(IServiceProvider services)
    {
        await PostgresFixture.BootstrapAdminAsync(services);
        var browser = new Browser(services);
        await browser.AccountsAsync(a => a.LoginAsync(new LoginRequest(PostgresFixture.AdminEmail, PostgresFixture.AdminPassword)));
        return browser;
    }

    /// <summary>Goes to Google and back: start, the provider's callback, then the platform's callback.</summary>
    private static async Task<string> SignInWithGoogleAsync(Browser browser, string key, string? email, string returnUrl, bool link = false)
    {
        var properties = await browser.AccountsAsync(a => a.StartExternalLoginAsync("google", returnUrl, link));
        await browser.ReturnFromProviderAsync(properties, key, email, email is null ? "Someone" : "Ana G");
        return await browser.AccountsAsync(a => a.CompleteExternalLoginAsync());
    }
}
