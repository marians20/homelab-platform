using System.Security.Claims;
using System.Text.Encodings.Web;
using Accounts;
using Actuators;
using ErrorReporting;
using Heating;
using HomeAssistantBridge.Abstractions;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistence.Entities;
using SensorCatalog;
using ActuatorError = Actuators.Errors.Error;

namespace Api.Tests;

/// <summary>
/// Runs the real API in memory, with Home Assistant replaced by <see cref="FakeDeviceCatalog"/> and the database
/// by <see cref="FakeSensorCatalog"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public FakeDeviceCatalog DeviceCatalog { get; } = new();

    public FakeSensorCatalog SensorCatalog { get; } = new();

    public FakeSensorReader SensorReader { get; } = new();

    public FakeActuatorCatalog Actuators { get; } = new();

    public FakeHeatingSetup HeatingSetup { get; } = new();

    public FakeHeatingZones HeatingZones { get; } = new();

    public FakeHeatingHolidays HeatingHolidays { get; } = new();

    public FakeSettingsTransfer SettingsTransfer { get; } = new();

    public FakeAccounts Accounts { get; } = new();

    public FakeUserAdministration Users { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // appsettings.json ships with an empty token, which fails options validation at startup.
        builder.UseSetting("HomeAssistant:Token", "test-token");

        // Keep the message consumers away from any real broker on this machine: they would take its messages.
        // Against an unreachable host they just keep retrying in the background.
        builder.UseSetting("RabbitMq:Host", "rabbitmq.invalid");

        // Never opened: the migrator is removed below and the catalog is faked.
        builder.UseSetting("ConnectionStrings:Postgres", "Host=postgres.invalid;Database=test");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDeviceCatalog>();
            services.AddSingleton<IDeviceCatalog>(DeviceCatalog);
            services.RemoveAll<ISensorReader>();
            services.AddSingleton<ISensorReader>(SensorReader);
            services.RemoveAll<IActuatorCatalog>();
            services.AddSingleton<IActuatorCatalog>(Actuators);
            services.RemoveAll<IHeatingSetup>();
            services.AddSingleton<IHeatingSetup>(HeatingSetup);
            services.RemoveAll<IHeatingZones>();
            services.AddSingleton<IHeatingZones>(HeatingZones);
            services.RemoveAll<IHeatingHolidays>();
            services.AddSingleton<IHeatingHolidays>(HeatingHolidays);
            services.RemoveAll<ISettingsTransfer>();
            services.AddSingleton<ISettingsTransfer>(SettingsTransfer);
            services.RemoveAll<ISensorCatalog>();
            services.AddSingleton<ISensorCatalog>(SensorCatalog);
            services.RemoveAll<IAccounts>();
            services.AddSingleton<IAccounts>(Accounts);
            services.RemoveAll<IUserAdministration>();
            services.AddSingleton<IUserAdministration>(Users);
            // Each would reach for the database at startup, which is not there.
            foreach (var name in new[] { "DatabaseMigrator", "AdminBootstrapper" })
            {
                services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType?.Name == name));
            }

            // The keys that protect cookies live in the database too; the host would retry it for a minute at startup.
            services.Configure<KeyManagementOptions>(keys => keys.XmlRepository = new InMemoryKeyRepository());

            // Signed in by the X-Test-Role header, as Admin when it is missing; the real policies decide.
            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = TestAuthHandler.SchemeName;
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                options.DefaultSignInScheme = TestAuthHandler.SchemeName;
            });
        });
    }
}

/// <summary>
/// Signs the request in as the role in the <c>X-Test-Role</c> header: <c>Admin</c>, <c>User</c>, <c>Guest</c>,
/// <c>Pending</c> (signed in, no role) or <c>Anonymous</c> (not signed in). Without the header: Admin.
/// </summary>
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";

    public const string Header = "X-Test-Role";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers[Header].FirstOrDefault() ?? Role.Admin;
        if (role == "Anonymous")
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        List<Claim> claims = [new(ClaimTypes.NameIdentifier, "1"), new(ClaimTypes.Name, $"Test {role}")];
        if (role != "Pending")
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}

public sealed class FakeDeviceCatalog : IDeviceCatalog
{
    public Func<IReadOnlyList<Device>> Handler { get; set; } = () => [];

    public Task<IReadOnlyList<Device>> ListDevicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Handler());
}

public sealed class FakeSensorCatalog : ISensorCatalog
{
    public Func<IReadOnlyList<CatalogSensor>> List { get; set; } = () => [];

    public Func<DiscoveryResult> Discover { get; set; } = () => new DiscoveryResult(0, 0, 0, 0);

    public Task<DiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Discover());

    public Task<IReadOnlyList<CatalogSensor>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(List());

    public Task<IReadOnlyList<SensorId>> GetPolledSensorIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<SensorId>>([]);
}

public sealed class FakeSensorReader : ISensorReader
{
    public Func<SensorId, DateTimeOffset, DateTimeOffset, IReadOnlyList<HistoryPoint>> History { get; set; } = (_, _, _) => [];

    public List<(SensorId Id, DateTimeOffset From, DateTimeOffset To)> HistoryRequests { get; } = [];

    public Task<SensorReading> GetAsync(SensorId id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<SensorReading>> GetManyAsync(IEnumerable<SensorId> ids, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<HistoryPoint>> GetHistoryAsync(
        SensorId id,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        HistoryRequests.Add((id, from, to));
        return Task.FromResult(History(id, from, to));
    }
}

public sealed class FakeActuatorCatalog : IActuatorCatalog
{
    public static readonly DateTimeOffset Seen = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public List<ActuatorInfo> Items { get; } = [];

    public List<(string Id, bool On)> Switched { get; } = [];

    public Task<ActuatorDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new ActuatorDiscoveryResult(Items.Count, 0, 0, Items.Count));

    public Task<IReadOnlyList<ActuatorInfo>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ActuatorInfo>>(Items);

    public Task<ActuatorInfo> SetKindAsync(string id, ActuatorKind? kind, CancellationToken cancellationToken = default) =>
        Task.FromResult(Replace(id, a => a with { Kind = kind }));

    public Task<ActuatorInfo> SwitchAsync(string id, bool on, CancellationToken cancellationToken = default)
    {
        var actuator = Replace(id, a => a with { State = on ? SwitchState.On : SwitchState.Off });
        Switched.Add((id, on));
        return Task.FromResult(actuator);
    }

    private ActuatorInfo Replace(string id, Func<ActuatorInfo, ActuatorInfo> change)
    {
        var index = Items.FindIndex(a => a.Id == id);
        if (index < 0)
        {
            throw new NotFoundException(ActuatorError.ActuatorNotFound.Code, ActuatorError.ActuatorNotFound.Format(id));
        }

        Items[index] = change(Items[index]);
        return Items[index];
    }
}

/// <summary>Data protection keys kept in memory, for a host without a database.</summary>
public sealed class InMemoryKeyRepository : IXmlRepository
{
    private readonly List<XElement> _keys = [];

    public IReadOnlyCollection<XElement> GetAllElements() => _keys.ToList();

    public void StoreElement(XElement element, string friendlyName) => _keys.Add(element);
}
