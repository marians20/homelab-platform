using HomeAssistantBridge.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HomeAssistantBridge.Tests;

public sealed class HomeAssistantOptionsTests
{
    [Fact]
    public void Binds_section_including_sensor_map()
    {
        var sp = Build(new()
        {
            ["HomeAssistant:BaseUrl"] = "https://ha.example.test",
            ["HomeAssistant:Token"] = "abc",
            ["HomeAssistant:TimeoutSeconds"] = "5",
            ["HomeAssistant:Sensors:living-room.temperature"] = "sensor.living_room_temperature",
        });

        var options = sp.GetRequiredService<IOptions<HomeAssistantOptions>>().Value;

        Assert.Equal(new Uri("https://ha.example.test"), options.BaseUrl);
        Assert.Equal("abc", options.Token);
        Assert.Equal(5, options.TimeoutSeconds);
        Assert.Equal("sensor.living_room_temperature", options.Sensors["Living-Room.Temperature"]);
    }

    [Fact]
    public void Configures_typed_http_client()
    {
        var sp = Build(new()
        {
            ["HomeAssistant:BaseUrl"] = "https://ha.example.test",
            ["HomeAssistant:Token"] = "abc",
        });

        Assert.NotNull(sp.GetRequiredService<HomeAssistantClient>());
        Assert.IsType<PlausibleSensorReader>(sp.GetRequiredService<ISensorReader>());
    }

    [Theory]
    [InlineData("living_room_temperature")]
    [InlineData("sensor.")]
    [InlineData(".living_room")]
    [InlineData("sensor.living room")]
    [InlineData("")]
    public void Rejects_sensor_map_values_that_are_not_entity_ids(string entityId)
    {
        var sp = Build(new()
        {
            ["HomeAssistant:BaseUrl"] = "https://ha.example.test",
            ["HomeAssistant:Token"] = "abc",
            ["HomeAssistant:Sensors:room.temp"] = entityId,
        });

        var ex = Assert.Throws<OptionsValidationException>(
            () => sp.GetRequiredService<IOptions<HomeAssistantOptions>>().Value);
        Assert.Contains("Sensors", ex.Message);
    }

    [Theory]
    [InlineData(null, "abc", "BaseUrl")]
    [InlineData("https://ha.example.test", null, "Token")]
    [InlineData("https://ha.example.test", "", "Token")]
    [InlineData("ftp://ha.example.test", "abc", "BaseUrl")]
    public void Rejects_invalid_configuration(string? baseUrl, string? token, string expectedMember)
    {
        var sp = Build(new()
        {
            ["HomeAssistant:BaseUrl"] = baseUrl,
            ["HomeAssistant:Token"] = token,
        });

        var ex = Assert.Throws<OptionsValidationException>(
            () => sp.GetRequiredService<IOptions<HomeAssistantOptions>>().Value);
        Assert.Contains(expectedMember, ex.Message);
    }

    private static IServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddHomeAssistantBridge();
        return services.BuildServiceProvider();
    }
}
