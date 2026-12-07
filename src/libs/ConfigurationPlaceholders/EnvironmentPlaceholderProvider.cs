using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace ConfigurationPlaceholders;

/// <summary>
/// Holds the expanded copy of every value from the other providers that contains a placeholder.
/// Being added last, its values win over the raw ones.
/// </summary>
internal sealed partial class EnvironmentPlaceholderProvider : ConfigurationProvider, IDisposable
{
    private readonly IConfigurationRoot _root;
    private readonly List<IDisposable> _reloadSubscriptions;

    public EnvironmentPlaceholderProvider(IConfigurationRoot root)
    {
        _root = root;

        // Not root.GetReloadToken(): it also fires on our own reload, which would loop forever.
        _reloadSubscriptions = root.Providers
            .Select(provider => ChangeToken.OnChange(provider.GetReloadToken, Reload))
            .ToList();
    }

    public override void Load()
    {
        var sources = _root.Providers.Where(provider => !ReferenceEquals(provider, this)).ToList();
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in sources.SelectMany(provider => AllKeys(provider, parentPath: null)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var value = CurrentValue(sources, key);
            if (value is not null && Placeholder().IsMatch(value))
            {
                data[key] = Placeholder().Replace(value, match => Environment.GetEnvironmentVariable(match.Groups[1].Value) ?? string.Empty);
            }
        }

        Data = data;
    }

    public void Dispose() => _reloadSubscriptions.ForEach(subscription => subscription.Dispose());

    // Same precedence as the configuration root: the last provider that has the key wins.
    private static string? CurrentValue(List<IConfigurationProvider> providers, string key)
    {
        for (var i = providers.Count - 1; i >= 0; i--)
        {
            if (providers[i].TryGet(key, out var value))
            {
                return value;
            }
        }

        return null;
    }

    private static IEnumerable<string> AllKeys(IConfigurationProvider provider, string? parentPath)
    {
        foreach (var child in provider.GetChildKeys([], parentPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var key = parentPath is null ? child : ConfigurationPath.Combine(parentPath, child);
            yield return key;

            foreach (var descendant in AllKeys(provider, key))
            {
                yield return descendant;
            }
        }
    }

    [GeneratedRegex(@"\$\{([A-Za-z_][A-Za-z0-9_]*)\}")]
    private static partial Regex Placeholder();

    private void Reload()
    {
        Load();
        OnReload();
    }
}
