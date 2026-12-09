using ErrorReporting;

namespace ConfigurationPlaceholders.Errors;

/// <summary>The errors the ConfigurationPlaceholders library reports. Codes are <c>CFG-</c> and four digits, never reused.</summary>
public static class Error
{
    public static readonly ErrorDefinition NotAConfigurationManager = new("CFG-0001", "Environment placeholders need a {Needed}; use AddEnvironmentPlaceholders().");
}
