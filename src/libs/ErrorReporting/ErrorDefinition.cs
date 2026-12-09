using System.Globalization;
using System.Text.RegularExpressions;

namespace ErrorReporting;

/// <summary>
/// One error the platform reports: a stable code and a description pattern with named placeholders, e.g.
/// <c>new ErrorDefinition("HEAT-0001", "There is no heating zone {ZoneId}.")</c>.
/// </summary>
/// <remarks>
/// A code is a project prefix and a four-digit number, e.g. <c>HEAT-0001</c>. Clients may branch on it, so it never
/// changes or gets reused once released. Placeholders are filled in order by <see cref="Format"/>; one may carry a
/// format, as in <c>{Time:HH\:mm}</c>.
/// </remarks>
public sealed partial class ErrorDefinition
{
    private readonly string[] _placeholders;

    /// <summary>Initializes a new instance of the <see cref="ErrorDefinition"/> class.</summary>
    /// <param name="code">The code, e.g. <c>HEAT-0001</c>.</param>
    /// <param name="pattern">The description, with a named placeholder for each value.</param>
    /// <exception cref="ArgumentException">The code is not a prefix and four digits.</exception>
    public ErrorDefinition(string code, string pattern)
    {
        if (!CodeShape().IsMatch(code))
        {
            throw new ArgumentException($"'{code}' is not an error code like HEAT-0001.", nameof(code));
        }

        Code = code;
        Pattern = pattern;
        _placeholders = [.. Placeholder().Matches(pattern).Select(m => m.Groups["name"].Value)];
    }

    /// <summary>Gets the code, e.g. <c>HEAT-0001</c>.</summary>
    public string Code { get; }

    /// <summary>Gets the description pattern, e.g. <c>There is no heating zone {ZoneId}.</c>.</summary>
    public string Pattern { get; }

    /// <summary>Gets the names of the placeholders, in order.</summary>
    public IReadOnlyList<string> Placeholders => _placeholders;

    /// <summary>Fills the placeholders with <paramref name="values"/>, in order.</summary>
    /// <param name="values">One value per placeholder; formatted with the invariant culture.</param>
    /// <returns>The description.</returns>
    /// <exception cref="ArgumentException">There are not as many values as placeholders.</exception>
    public string Format(params object?[] values)
    {
        if (values.Length != _placeholders.Length)
        {
            throw new ArgumentException(
                $"{Code} has {_placeholders.Length} placeholder(s) but was given {values.Length} value(s).", nameof(values));
        }

        var next = 0;
        return Placeholder().Replace(Pattern, match =>
        {
            var value = values[next++];
            var format = match.Groups["format"].Success ? match.Groups["format"].Value : null;
            return value is IFormattable formattable
                ? formattable.ToString(format, CultureInfo.InvariantCulture)
                : value?.ToString() ?? string.Empty;
        });
    }

    /// <inheritdoc />
    public override string ToString() => $"{Code}: {Pattern}";

    [GeneratedRegex(@"^[A-Z]+-\d{4}$")]
    private static partial Regex CodeShape();

    [GeneratedRegex(@"\{(?<name>\w+)(?::(?<format>[^}]+))?\}")]
    private static partial Regex Placeholder();
}
