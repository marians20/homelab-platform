using Microsoft.Extensions.Logging;

namespace Accounts;

/// <summary>The log messages of the Accounts project, generated at compile time. Passwords are never logged.</summary>
internal static partial class AccountsLog
{
    [LoggerMessage(LogLevel.Information, "Account {UserId} '{Name}' created with {Provider}; it waits for approval")]
    public static partial void AccountCreated(this ILogger logger, int userId, string name, string provider);

    [LoggerMessage(LogLevel.Information, "Account {UserId} signed in with {Provider}")]
    public static partial void SignedIn(this ILogger logger, int userId, string provider);

    [LoggerMessage(LogLevel.Warning, "Account {UserId} is locked after too many wrong passwords")]
    public static partial void LockedOut(this ILogger logger, int userId);

    [LoggerMessage(LogLevel.Information, "Account {UserId} connected {Provider}")]
    public static partial void LoginConnected(this ILogger logger, int userId, string provider);

    [LoggerMessage(LogLevel.Information, "Account {UserId} '{Name}' now has the role {Role}")]
    public static partial void RoleChanged(this ILogger logger, int userId, string name, string role);

    [LoggerMessage(LogLevel.Information, "Account {UserId} '{Name}' deleted")]
    public static partial void AccountDeleted(this ILogger logger, int userId, string name);

    [LoggerMessage(LogLevel.Information, "Account {UserId} ({Email}) is the admin")]
    public static partial void AdminBootstrapped(this ILogger logger, int userId, string email);

    [LoggerMessage(LogLevel.Warning, "There is no admin, and Accounts:Admin:Email is empty: nobody can approve accounts")]
    public static partial void NoAdmin(this ILogger logger);

    [LoggerMessage(LogLevel.Error, "The admin {Email} could not be created: {Reason}")]
    public static partial void AdminNotCreated(this ILogger logger, string email, string reason);
}
