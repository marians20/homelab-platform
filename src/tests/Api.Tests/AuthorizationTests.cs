using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Accounts;
using Api.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Api.Tests;

/// <summary>Who may call what: every action's policy pinned, and the policies checked through HTTP.</summary>
[Collection(ApiCollection.Name)]
public sealed class AuthorizationTests(ApiFactory factory)
{
    /// <summary>Every action, with the policy it needs; <c>Anonymous</c> for <c>[AllowAnonymous]</c>.</summary>
    private static readonly Dictionary<string, string> Expected = new()
    {
        ["Actuators.List"] = Policies.Operator,
        ["Actuators.Discover"] = Policies.Administrator,
        ["Actuators.SetKind"] = Policies.Administrator,
        ["Actuators.SetState"] = Policies.Operator,
        ["Auth.Me"] = "Anonymous",
        ["Auth.Providers"] = "Anonymous",
        ["Auth.Register"] = "Anonymous",
        ["Auth.Login"] = "Anonymous",
        ["Auth.Logout"] = "Anonymous",
        ["Auth.External"] = "Anonymous",
        ["Auth.ExternalCallback"] = "Anonymous",
        ["Devices.List"] = Policies.Operator,
        ["Heating.GetSettings"] = Policies.Viewer,
        ["Heating.UpdateSettings"] = Policies.Administrator,
        ["Heating.SetEnabled"] = Policies.Operator,
        ["Heating.GetLevels"] = Policies.Viewer,
        ["Heating.SetLevels"] = Policies.Operator,
        ["Heating.GetTargets"] = Policies.Viewer,
        ["Heating.GetStatus"] = Policies.Viewer,
        ["HeatingHolidays.List"] = Policies.Viewer,
        ["HeatingHolidays.Create"] = Policies.Operator,
        ["HeatingHolidays.Update"] = Policies.Operator,
        ["HeatingHolidays.Delete"] = Policies.Operator,
        ["HeatingZones.List"] = Policies.Viewer,
        ["HeatingZones.Get"] = Policies.Viewer,
        ["HeatingZones.Create"] = Policies.Operator,
        ["HeatingZones.Update"] = Policies.Operator,
        ["HeatingZones.Delete"] = Policies.Operator,
        ["HeatingZones.SetProgram"] = Policies.Operator,
        ["HeatingZones.Hold"] = Policies.Operator,
        ["HeatingZones.Boost"] = Policies.Operator,
        ["HeatingZones.ClearOverride"] = Policies.Operator,
        ["Sensors.List"] = Policies.Viewer,
        ["Sensors.Discover"] = Policies.Administrator,
        ["Sensors.History"] = Policies.Viewer,
        ["SettingsTransfer.Export"] = Policies.Operator,
        ["SettingsTransfer.Import"] = Policies.Administrator,
        ["Users.List"] = Policies.Administrator,
        ["Users.SetRole"] = Policies.Administrator,
        ["Users.Delete"] = Policies.Administrator,
    };

    [Fact]
    public void Every_action_names_its_policy_and_each_is_the_agreed_one()
    {
        var actions = typeof(Program).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ControllerBase)) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
                .Select(m => (Name: $"{t.Name.Replace("Controller", string.Empty, StringComparison.Ordinal)}.{m.Name}", Method: m)))
            .ToDictionary(a => a.Name, a => PolicyOf(a.Method));

        Assert.Equal(Expected.OrderBy(e => e.Key), actions.OrderBy(a => a.Key));
    }

    [Fact]
    public void The_sensor_hub_needs_an_approved_account() =>
        Assert.Equal(Policies.Viewer, typeof(SensorsHub).GetCustomAttribute<AuthorizeAttribute>()?.Policy);

    [Theory]
    [InlineData("Anonymous", "GET", "/api/v1/heating/status", HttpStatusCode.Unauthorized)]
    [InlineData("Pending", "GET", "/api/v1/heating/status", HttpStatusCode.Forbidden)]
    [InlineData("Guest", "GET", "/api/v1/heating/status", HttpStatusCode.OK)]
    [InlineData("Guest", "GET", "/api/v1/sensors", HttpStatusCode.OK)]
    [InlineData("Guest", "GET", "/api/v1/heating/zones", HttpStatusCode.OK)]
    [InlineData("Guest", "PUT", "/api/v1/heating/levels", HttpStatusCode.Forbidden)]
    [InlineData("Guest", "PUT", "/api/v1/heating/enabled", HttpStatusCode.Forbidden)]
    [InlineData("Guest", "GET", "/api/v1/actuators", HttpStatusCode.Forbidden)]
    [InlineData("Guest", "GET", "/api/v1/devices", HttpStatusCode.Forbidden)]
    [InlineData("Guest", "GET", "/api/v1/settings/export", HttpStatusCode.Forbidden)]
    [InlineData("User", "PUT", "/api/v1/heating/levels", HttpStatusCode.OK)]
    [InlineData("User", "PUT", "/api/v1/heating/enabled", HttpStatusCode.OK)]
    [InlineData("User", "GET", "/api/v1/actuators", HttpStatusCode.OK)]
    [InlineData("User", "PUT", "/api/v1/heating/settings", HttpStatusCode.Forbidden)]
    [InlineData("User", "POST", "/api/v1/sensors/discover", HttpStatusCode.Forbidden)]
    [InlineData("User", "POST", "/api/v1/actuators/discover", HttpStatusCode.Forbidden)]
    [InlineData("User", "POST", "/api/v1/settings/import", HttpStatusCode.Forbidden)]
    [InlineData("User", "GET", "/api/v1/users", HttpStatusCode.Forbidden)]
    [InlineData("User", "GET", "/openapi/v1.json", HttpStatusCode.Forbidden)]
    [InlineData("Admin", "GET", "/api/v1/users", HttpStatusCode.OK)]
    [InlineData("Admin", "GET", "/openapi/v1.json", HttpStatusCode.OK)]
    [InlineData("Anonymous", "GET", "/api/v1/auth/providers", HttpStatusCode.OK)]
    [InlineData("Anonymous", "POST", "/hubs/sensors/negotiate?negotiateVersion=1", HttpStatusCode.Unauthorized)]
    public async Task Each_role_gets_what_its_policy_allows(string role, string method, string path, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.Add(TestAuthHandler.Header, role);
        request.Content = path switch
        {
            "/api/v1/heating/levels" => JsonContent.Create(new Dictionary<string, decimal>()),
            "/api/v1/heating/enabled" => JsonContent.Create(new { enabled = true }),
            _ when method != "GET" => JsonContent.Create(new { }),
            _ => null,
        };

        using var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Being_refused_answers_problem_details()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/users");
        request.Headers.Add(TestAuthHandler.Header, "Guest");

        using var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static string PolicyOf(MethodInfo action) =>
        action.GetCustomAttribute<AllowAnonymousAttribute>() is not null
            ? "Anonymous"
            : action.GetCustomAttribute<AuthorizeAttribute>()?.Policy ?? "none";
}
