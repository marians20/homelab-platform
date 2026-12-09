using ConfigurationPlaceholders.Errors;
using Microsoft.Extensions.Configuration;

namespace ConfigurationPlaceholders;

internal sealed class EnvironmentPlaceholderSource : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) =>
        builder is IConfigurationRoot root
            ? new EnvironmentPlaceholderProvider(root)
            : Throw.NotAConfigurationManager<IConfigurationProvider>();
}
