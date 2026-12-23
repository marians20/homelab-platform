using ErrorReporting;

namespace Accounts.Errors;

/// <summary>The errors the Accounts module reports. Codes are <c>ACC-</c> and four digits, never reused.</summary>
public static class Error
{
    public static readonly ErrorDefinition EmailTaken = new("ACC-0001", "An account with the email '{Email}' already exists.");

    public static readonly ErrorDefinition AccountRejected = new("ACC-0002", "The account was not saved: {Reasons}");

    public static readonly ErrorDefinition WrongCredentials = new("ACC-0003", "Wrong email or password.");

    public static readonly ErrorDefinition LockedOut = new("ACC-0004", "Too many failed sign-ins: try again in a few minutes.");

    public static readonly ErrorDefinition UserNotFound = new("ACC-0005", "There is no account {UserId}.");

    public static readonly ErrorDefinition LastAdmin = new("ACC-0006", "'{User}' is the last admin: make someone else admin first.");

    public static readonly ErrorDefinition OwnAccount = new("ACC-0007", "You cannot change or delete your own account here.");

    public static readonly ErrorDefinition UnknownProvider = new("ACC-0008", "Sign-in with '{Provider}' is not set up.");

    public static readonly ErrorDefinition UnknownRole = new("ACC-0009", "'{Role}' is not a role; use Admin, User or Guest.");

    public static readonly ErrorDefinition ReturnUrlNotAllowed = new("ACC-0010", "The return address '{Url}' is not allowed.");

    public static readonly ErrorDefinition ExternalEmailTaken = new(
        "ACC-0011",
        "An account with the email '{Email}' already exists. Sign in to it, then connect {Provider} from the account menu.");

    public static readonly ErrorDefinition ExternalLoginFailed = new("ACC-0012", "Sign-in with {Provider} did not complete.");

    public static readonly ErrorDefinition ExternalLoginTaken = new("ACC-0013", "This {Provider} login already belongs to another account.");
}
