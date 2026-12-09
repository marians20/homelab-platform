using System.Diagnostics.CodeAnalysis;
using ErrorReporting;

namespace Persistence.Errors;

/// <summary>Throws the exception for each <see cref="Error"/>.</summary>
internal static class Throw
{
    [DoesNotReturn]
    public static void ConnectionStringMissing(string name) =>
        throw new CodedException(Error.ConnectionStringMissing.Code, Error.ConnectionStringMissing.Format(name));
}
