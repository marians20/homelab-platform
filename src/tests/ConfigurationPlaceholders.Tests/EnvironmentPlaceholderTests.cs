using Microsoft.Extensions.Configuration;

namespace ConfigurationPlaceholders.Tests;

public sealed class EnvironmentPlaceholderTests : IDisposable
{
    // Unique names, so tests running in parallel never see each other's variables.
    private readonly string _variable = "PLACEHOLDER_TEST_" + Guid.NewGuid().ToString("N");
    private readonly string _otherVariable = "PLACEHOLDER_TEST_" + Guid.NewGuid().ToString("N");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(_variable, null);
        Environment.SetEnvironmentVariable(_otherVariable, null);
    }

    [Fact]
    public void Replaces_placeholder_with_environment_variable()
    {
        Environment.SetEnvironmentVariable(_variable, "secret");

        var configuration = Build(new() { ["HomeAssistant:Token"] = $"${{{_variable}}}" });

        Assert.Equal("secret", configuration["HomeAssistant:Token"]);
    }

    [Fact]
    public void Replaces_several_placeholders_inside_text()
    {
        Environment.SetEnvironmentVariable(_variable, "host");
        Environment.SetEnvironmentVariable(_otherVariable, "8123");

        var configuration = Build(new() { ["Url"] = $"https://${{{_variable}}}:${{{_otherVariable}}}/api" });

        Assert.Equal("https://host:8123/api", configuration["Url"]);
    }

    [Fact]
    public void Unset_variable_becomes_empty_string()
    {
        var configuration = Build(new() { ["Token"] = $"${{{_variable}}}" });

        Assert.Equal(string.Empty, configuration["Token"]);
    }

    [Fact]
    public void Expands_nested_keys_and_array_items()
    {
        Environment.SetEnvironmentVariable(_variable, "value");

        var configuration = Build(new()
        {
            ["A:B:C"] = $"${{{_variable}}}",
            ["List:0"] = $"${{{_variable}}}",
        });

        Assert.Equal("value", configuration["A:B:C"]);
        Assert.Equal("value", configuration["List:0"]);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("$HOME")]
    [InlineData("${}")]
    [InlineData("${1ABC}")]
    [InlineData("${NOT CLOSED")]
    public void Leaves_other_values_unchanged(string value)
    {
        var configuration = Build(new() { ["Key"] = value });

        Assert.Equal(value, configuration["Key"]);
    }

    [Fact]
    public void Expands_the_value_that_wins_across_sources()
    {
        Environment.SetEnvironmentVariable(_variable, "from-env");

        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Token"] = "literal" });
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Token"] = $"${{{_variable}}}" });
        configuration.AddEnvironmentPlaceholders();

        Assert.Equal("from-env", configuration["Token"]);
    }

    [Fact]
    public void Source_added_afterwards_overrides_expanded_value()
    {
        Environment.SetEnvironmentVariable(_variable, "from-env");

        var configuration = Build(new() { ["Token"] = $"${{{_variable}}}" });
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Token"] = "override" });

        Assert.Equal("override", configuration["Token"]);
    }

    [Fact]
    public void Expands_again_when_a_source_reloads()
    {
        Environment.SetEnvironmentVariable(_variable, "first");
        Environment.SetEnvironmentVariable(_otherVariable, "second");
        var source = new ReloadableSource();
        source.Provider.SetAndReload("Token", $"${{{_variable}}}");

        var configuration = new ConfigurationManager();
        ((IConfigurationBuilder)configuration).Add(source);
        configuration.AddEnvironmentPlaceholders();
        Assert.Equal("first", configuration["Token"]);

        source.Provider.SetAndReload("Token", $"${{{_otherVariable}}}");

        Assert.Equal("second", configuration["Token"]);
    }

    private static ConfigurationManager Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(values);
        configuration.AddEnvironmentPlaceholders();
        return configuration;
    }

    private sealed class ReloadableSource : IConfigurationSource
    {
        public ReloadableProvider Provider { get; } = new();

        public IConfigurationProvider Build(IConfigurationBuilder builder) => Provider;
    }

    private sealed class ReloadableProvider : ConfigurationProvider
    {
        public void SetAndReload(string key, string value)
        {
            Data[key] = value;
            OnReload();
        }
    }
}
