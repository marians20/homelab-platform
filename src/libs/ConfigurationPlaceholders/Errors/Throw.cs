using System.Diagnostics.CodeAnalysis;
using ErrorReporting;
using Microsoft.Extensions.Configuration;

namespace ConfigurationPlaceholders.Errors;

/// <summary>Throws the exception for each <see cref="Error"/>.</summary>
/// <remarks>A method that returns <c>T</c> never returns; it can stand where an expression is needed.</remarks>
internal static class Throw
{
    [DoesNotReturn]
    public static T NotAConfigurationManager<T>() =>
        throw new CodedException(Error.NotAConfigurationManager.Code, Error.NotAConfigurationManager.Format(nameof(ConfigurationManager)));
}
