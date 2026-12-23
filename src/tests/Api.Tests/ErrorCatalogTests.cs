using System.Reflection;
using ErrorReporting;

namespace Api.Tests;

/// <summary>Every project's error catalog, found through the Api's references, so a new catalog is checked too.</summary>
public sealed class ErrorCatalogTests
{
    private static readonly IReadOnlyList<(Type Catalog, ErrorDefinition Error)> Errors = FindErrors();

    [Fact]
    public void Every_project_has_its_catalog_checked()
    {
        string[] expected = ["Accounts", "Actuators", "ConfigurationPlaceholders", "Heating", "HomeAssistantBridge", "Persistence"];

        Assert.Equal(expected, Errors.Select(e => e.Catalog.Assembly.GetName().Name!).Distinct().Order());
    }

    [Fact]
    public void Codes_are_unique()
    {
        var duplicates = Errors.GroupBy(e => e.Error.Code).Where(g => g.Count() > 1).Select(g => g.Key);

        Assert.Empty(duplicates);
    }

    [Fact]
    public void Each_project_has_one_prefix_of_its_own()
    {
        var prefixes = Errors
            .GroupBy(e => e.Catalog)
            .Select(g => g.Select(e => e.Error.Code.Split('-')[0]).Distinct().ToList())
            .ToList();

        Assert.All(prefixes, p => Assert.Single(p));
        Assert.Equal(prefixes.Count, prefixes.Select(p => p[0]).Distinct().Count());
    }

    private static List<(Type Catalog, ErrorDefinition Error)> FindErrors()
    {
        var seen = new HashSet<string>();
        var pending = new Queue<Assembly>([typeof(Program).Assembly]);
        var errors = new List<(Type Catalog, ErrorDefinition Error)>();
        while (pending.TryDequeue(out var assembly))
        {
            if (!seen.Add(assembly.GetName().Name!))
            {
                continue;
            }

            errors.AddRange(assembly.GetTypes()
                .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static), (t, f) => (t, f))
                .Where(x => x.f.FieldType == typeof(ErrorDefinition))
                .Select(x => (x.t, (ErrorDefinition)x.f.GetValue(null)!)));

            foreach (var reference in assembly.GetReferencedAssemblies().Where(r => !IsFramework(r.Name!)))
            {
                pending.Enqueue(Assembly.Load(reference));
            }
        }

        return errors;
    }

    private static bool IsFramework(string name) =>
        name.StartsWith("System", StringComparison.Ordinal)
        || name.StartsWith("Microsoft", StringComparison.Ordinal)
        || name is "netstandard" or "mscorlib";
}
