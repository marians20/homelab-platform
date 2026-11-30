using Microsoft.Extensions.Configuration;

namespace ConfigurationPlaceholders;

public static class ConfigurationManagerExtensions
{
    /// <summary>
    /// Replaces <c>${NAME}</c> placeholders in configuration values with the value of the environment variable
    /// <c>NAME</c>. An unset variable becomes an empty string.
    /// </summary>
    /// <remarks>
    /// Call it after every other configuration source has been added: it expands the values those sources
    /// provide, and a source added later overrides the expanded values.
    /// </remarks>
    public static ConfigurationManager AddEnvironmentPlaceholders(this ConfigurationManager configuration)
    {
        ((IConfigurationBuilder)configuration).Add(new EnvironmentPlaceholderSource());
        return configuration;
    }
}
