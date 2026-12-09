using System.Net;
using System.Text;
using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;

namespace HomeAssistantBridge.Tests;

/// <summary>
/// Exercises the real DI registration (resilience pipeline included) with a fake network handler.
/// </summary>
public sealed class ResilienceAndHealthTests
{
    private const string StateJson = """
        {"entity_id":"sensor.t","state":"20","attributes":{},"last_changed":"2026-11-30T09:00:00+00:00","last_updated":"2026-11-30T09:00:00+00:00"}
        """;

    [Fact]
    public async Task Transient_failures_are_retried_until_success()
    {
        var calls = 0;
        var handler = new FakeHttpMessageHandler((_, _) => Task.FromResult(
            ++calls <= 2 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Ok(StateJson)));
        await using var sp = Build(handler);

        var reading = await sp.GetRequiredService<ISensorReader>().GetAsync("room.temp");

        Assert.Equal(20d, reading.NumericValue);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Gives_up_after_max_retries_with_transient_failure()
    {
        var handler = FakeHttpMessageHandler.Status(HttpStatusCode.BadGateway);
        await using var sp = Build(handler);

        var ex = await Assert.ThrowsAsync<SensorReadException>(
            () => sp.GetRequiredService<ISensorReader>().GetAsync("room.temp"));

        Assert.Equal(SensorReadFailure.Transient, ex.Failure);
        Assert.Equal(3, handler.Requests.Count); // 1 attempt + 2 retries
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Non_transient_responses_are_not_retried(HttpStatusCode status)
    {
        var handler = FakeHttpMessageHandler.Status(status);
        await using var sp = Build(handler);

        await Assert.ThrowsAsync<SensorReadException>(
            () => sp.GetRequiredService<ISensorReader>().GetAsync("room.temp"));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Hanging_server_times_out_per_attempt_then_retries()
    {
        var calls = 0;
        var handler = new FakeHttpMessageHandler(async (_, ct) =>
        {
            if (++calls == 1)
            {
                await Task.Delay(Timeout.Infinite, ct); // cancelled by the 1s attempt timeout
            }

            return Ok(StateJson);
        });
        await using var sp = Build(handler, timeoutSeconds: 1);

        var reading = await sp.GetRequiredService<ISensorReader>().GetAsync("room.temp");

        Assert.Equal(SensorStatus.Ok, reading.Status);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Resilience_settings_follow_options()
    {
        var resilience = new HttpStandardResilienceOptions();

        ServiceCollectionExtensions.ConfigureResilience(resilience, new HomeAssistantOptions { TimeoutSeconds = 60, MaxRetries = 3 });

        Assert.Equal(TimeSpan.FromSeconds(60), resilience.AttemptTimeout.Timeout);
        Assert.Equal(3, resilience.Retry.MaxRetryAttempts);
        Assert.True(resilience.TotalRequestTimeout.Timeout >= TimeSpan.FromSeconds(60 * 4));
        Assert.True(resilience.CircuitBreaker.SamplingDuration >= TimeSpan.FromSeconds(120));
    }

    [Fact]
    public async Task Health_check_is_healthy_when_api_responds()
    {
        await using var sp = Build(new FakeHttpMessageHandler((_, _) => Task.FromResult(Ok("""{"message":"API running."}"""))));

        var report = await sp.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        Assert.Equal(HealthStatus.Healthy, report.Entries["home-assistant"].Status);
    }

    [Fact]
    public async Task Health_check_reports_rejected_token()
    {
        await using var sp = Build(FakeHttpMessageHandler.Status(HttpStatusCode.Unauthorized));

        var entry = (await sp.GetRequiredService<HealthCheckService>().CheckHealthAsync()).Entries["home-assistant"];

        Assert.Equal(HealthStatus.Unhealthy, entry.Status);
        Assert.Equal(nameof(SensorReadFailure.Unauthorized), entry.Data["failure"]);
        Assert.Equal(Errors.Error.TokenRejected.Code, entry.Data["code"]);
    }

    private static ServiceProvider Build(FakeHttpMessageHandler handler, int timeoutSeconds = 10)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HomeAssistant:BaseUrl"] = "https://ha.example.test",
            ["HomeAssistant:Token"] = "abc",
            ["HomeAssistant:TimeoutSeconds"] = timeoutSeconds.ToString(),
            ["HomeAssistant:MaxRetries"] = "2",
            ["HomeAssistant:Sensors:room.temp"] = "sensor.t",

            // These tests count requests; the plausibility check would add a history read.
            ["SensorPlausibility:Enabled"] = "false",
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddHomeAssistantBridge();
        services.AddHealthChecks().AddHomeAssistant();

        // Same named client as AddHomeAssistantBridge registers: swap only the network layer.
        services.AddHttpClient<HomeAssistantClient>().ConfigurePrimaryHttpMessageHandler(() => handler);

        return services.BuildServiceProvider();
    }

    private static HttpResponseMessage Ok(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
