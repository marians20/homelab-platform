namespace ErrorReporting;

/// <summary>A failure reported under an <see cref="ErrorDefinition"/>'s code. The Api answers it with a 500.</summary>
/// <param name="code">The error's code, e.g. <c>DB-0001</c>.</param>
/// <param name="message">The error's description, filled in.</param>
/// <param name="innerException">The failure that caused it, if any.</param>
public class CodedException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>Gets the error's code, e.g. <c>DB-0001</c>.</summary>
    public string Code { get; } = code;
}

/// <summary>What the caller asked for does not exist. The Api answers it with a 404.</summary>
/// <param name="code">The error's code.</param>
/// <param name="message">The error's description, filled in.</param>
public sealed class NotFoundException(string code, string message) : CodedException(code, message);

/// <summary>The caller could not be signed in, e.g. a wrong password. The Api answers it with a 401.</summary>
/// <param name="code">The error's code.</param>
/// <param name="message">The error's description, filled in.</param>
public sealed class UnauthorizedException(string code, string message) : CodedException(code, message);

/// <summary>A change was refused because it does not make sense. The Api answers it with a 400.</summary>
/// <param name="code">The error's code.</param>
/// <param name="message">The error's description, filled in.</param>
/// <param name="innerException">The refusal it wraps, if any.</param>
public sealed class ValidationException(string code, string message, Exception? innerException = null)
    : CodedException(code, message, innerException);
