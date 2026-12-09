using ErrorReporting;

namespace Persistence.Errors;

/// <summary>The errors the Persistence project reports. Codes are <c>DB-</c> and four digits, never reused.</summary>
public static class Error
{
    public static readonly ErrorDefinition ConnectionStringMissing = new("DB-0001", "Connection string 'ConnectionStrings:{Name}' is missing.");
}
