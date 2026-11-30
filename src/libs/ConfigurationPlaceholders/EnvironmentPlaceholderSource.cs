using Microsoft.Extensions.Configuration;

namespace ConfigurationPlaceholders;

internal sealed class EnvironmentPlaceholderSource : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) =>
        builder is IConfigurationRoot root
            ? new EnvironmentPlaceholderProvider(root)
            : throw new NotSupportedException(
                $"Environment placeholders need a {nameof(ConfigurationManager)}; use AddEnvironmentPlaceholders().");
}
