using System.Diagnostics.CodeAnalysis;
using ErrorReporting;

namespace Actuators.Errors;

/// <summary>Throws the exception for each <see cref="Error"/>.</summary>
/// <remarks>A method that returns <c>T</c> never returns; it can stand where an expression is needed, e.g. after <c>??</c>.</remarks>
internal static class Throw
{
    [DoesNotReturn]
    public static T ActuatorNotFound<T>(string actuatorId) =>
        throw new NotFoundException(Error.ActuatorNotFound.Code, Error.ActuatorNotFound.Format(actuatorId));
}
