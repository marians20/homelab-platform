using Microsoft.Extensions.Logging;

namespace Persistence;

/// <summary>The log messages of the Persistence project, generated at compile time.</summary>
internal static partial class PersistenceLog
{
    [LoggerMessage(LogLevel.Information, "Applying {Count} database migration(s): {Migrations}")]
    public static partial void ApplyingMigrations(this ILogger logger, int count, IReadOnlyList<string> migrations);
}
