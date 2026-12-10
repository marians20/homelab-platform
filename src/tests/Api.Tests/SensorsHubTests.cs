using System.Net;
using Api.Caching;
using Api.Hubs;
using Api.Messaging;
using Api.Models;
using Messaging.Sensors;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMqAdapter;

namespace Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class SensorsHubTests(ApiFactory factory)
{
    [Fact]
    public async Task A_reading_from_the_worker_is_pushed_to_connected_clients()
    {
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, SensorsHub.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        var received = new TaskCompletionSource<SensorReadingUpdate>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<SensorReadingUpdate>(SensorsHub.ReadingEvent, update => received.TrySetResult(update));
        await connection.StartAsync();

        var broadcaster = new SensorReadingBroadcaster(
            factory.Services.GetRequiredService<IHubContext<SensorsHub>>(),
            factory.Services.GetRequiredService<SensorReadingCache>(),
            NullLogger<SensorReadingBroadcaster>.Instance);
        var changed = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
        await broadcaster.HandleAsync(
            new SensorReadingMessage("kitchen-temperature", "21.5", 21.5, "°C", SensorState.Ok, changed, changed, Estimated: true),
            new MessageContext("m1", "reading.kitchen-temperature", false, 1),
            CancellationToken.None);

        var update = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new SensorReadingUpdate("kitchen-temperature", 21.5, "°C", "Ok", changed, Estimated: true), update);
    }

    [Fact]
    public async Task The_frontend_origin_is_allowed_with_credentials()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/sensors");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        using var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("http://localhost:5173", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
    }
}
