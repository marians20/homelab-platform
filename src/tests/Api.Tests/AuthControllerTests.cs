using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Accounts;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuthControllerTests
{
    private readonly ApiFactory _factory;

    public AuthControllerTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Accounts.Current = null;
        _factory.Accounts.Providers.Clear();
        _factory.Users.Items.Clear();
    }

    [Fact]
    public async Task Me_is_401_when_nobody_is_signed_in_and_the_account_otherwise()
    {
        using var nobody = await Anonymous().GetAsync("/api/v1/auth/me");
        _factory.Accounts.Current = new AccountInfo(3, "ana@home.lan", "Ana", null, ["Local", "Google"]);
        var ana = await Anonymous().GetFromJsonAsync<JsonElement>("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, nobody.StatusCode);
        Assert.Equal(JsonValueKind.Null, ana.GetProperty("role").ValueKind);
        Assert.Equal("Ana", ana.GetProperty("displayName").GetString());
        Assert.Equal(["Local", "Google"], ana.GetProperty("logins").EnumerateArray().Select(l => l.GetString()));
    }

    [Fact]
    public async Task The_configured_providers_are_listed()
    {
        _factory.Accounts.Providers.Add(new ExternalProvider("GitHub", "GitHub"));

        var providers = await Anonymous().GetFromJsonAsync<JsonElement>("/api/v1/auth/providers");

        Assert.Equal("GitHub", providers[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_wrong_password_is_401_with_its_code()
    {
        using var response = await Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { email = "ana@home.lan", password = "nope" });
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("ACC-0003", problem.GetProperty("code").GetString());
        Assert.Equal("Wrong email or password.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Signing_in_returns_the_account()
    {
        var account = await (await Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { email = "ana@home.lan", password = "right password" }))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("User", account.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Registering_sends_the_request_on_and_a_bad_email_is_400()
    {
        using var created = await Anonymous().PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email = "ana@home.lan", password = "long enough password", displayName = "Ana" });
        using var bad = await Anonymous().PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email = "not an email", password = "long enough password", displayName = "Ana" });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Contains(_factory.Accounts.Registered, r => r.Email == "ana@home.lan" && r.DisplayName == "Ana");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Signing_out_is_204()
    {
        var before = _factory.Accounts.LoggedOut;

        using var response = await Anonymous().PostAsync("/api/v1/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(before + 1, _factory.Accounts.LoggedOut);
    }

    [Fact]
    public async Task A_provider_that_is_not_set_up_is_404_and_the_callback_sends_the_browser_back()
    {
        var client = _factory.CreateClient(new() { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(TestAuthHandler.Header, "Anonymous");

        using var unknown = await client.GetAsync("/api/v1/auth/external/Twitter?returnUrl=/");
        using var callback = await client.GetAsync("/api/v1/auth/external/callback");

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/heating", callback.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task An_admin_lists_accounts_approves_one_and_deletes_one()
    {
        _factory.Users.Items.Add(new UserInfo(4, "bob@home.lan", "Bob", null, ["Google"], FakeUserAdministration.Created, null));
        _factory.Users.Items.Add(new UserInfo(5, "eve@home.lan", "Eve", "Guest", ["Local"], FakeUserAdministration.Created, null));
        var admin = _factory.CreateClient();

        var listed = await admin.GetFromJsonAsync<JsonElement>("/api/v1/users");
        using var approved = await admin.PutAsJsonAsync("/api/v1/users/4/role", new { role = "User" });
        using var deleted = await admin.DeleteAsync("/api/v1/users/5");

        Assert.Equal(2, listed.GetArrayLength());
        Assert.Equal("User", (await approved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal([4], _factory.Users.Items.Select(u => u.Id));
    }

    private HttpClient Anonymous()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.Header, "Anonymous");
        return client;
    }
}
