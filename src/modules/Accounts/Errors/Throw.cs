using System.Diagnostics.CodeAnalysis;
using ErrorReporting;

namespace Accounts.Errors;

/// <summary>Throws the exception for each <see cref="Error"/>.</summary>
/// <remarks>A method that returns <c>T</c> never returns; it can stand where an expression is needed, e.g. after <c>??</c>.</remarks>
internal static class Throw
{
    [DoesNotReturn]
    public static void EmailTaken(string email) => throw Invalid(Error.EmailTaken, email);

    [DoesNotReturn]
    public static void AccountRejected(IEnumerable<string> reasons) => throw Invalid(Error.AccountRejected, string.Join(" ", reasons));

    [DoesNotReturn]
    public static T WrongCredentials<T>() => throw new UnauthorizedException(Error.WrongCredentials.Code, Error.WrongCredentials.Format());

    [DoesNotReturn]
    public static T LockedOut<T>() => throw new UnauthorizedException(Error.LockedOut.Code, Error.LockedOut.Format());

    [DoesNotReturn]
    public static T UserNotFound<T>(int userId) => throw new NotFoundException(Error.UserNotFound.Code, Error.UserNotFound.Format(userId));

    [DoesNotReturn]
    public static void LastAdmin(string user) => throw Invalid(Error.LastAdmin, user);

    [DoesNotReturn]
    public static void OwnAccount() => throw Invalid(Error.OwnAccount);

    [DoesNotReturn]
    public static void UnknownProvider(string provider) =>
        throw new NotFoundException(Error.UnknownProvider.Code, Error.UnknownProvider.Format(provider));

    [DoesNotReturn]
    public static void UnknownRole(string role) => throw Invalid(Error.UnknownRole, role);

    [DoesNotReturn]
    public static void ReturnUrlNotAllowed(string url) => throw Invalid(Error.ReturnUrlNotAllowed, url);

    private static ValidationException Invalid(ErrorDefinition error, params object?[] values) => new(error.Code, error.Format(values));
}
