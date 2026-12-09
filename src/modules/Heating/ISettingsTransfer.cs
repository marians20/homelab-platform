namespace Heating;

/// <summary>Copies the configuration between databases, e.g. from a laptop to the mini PC and back.</summary>
public interface ISettingsTransfer
{
    /// <summary>Reads the whole configuration.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The configuration, ready to be saved as a file.</returns>
    Task<SettingsFile> ExportAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the configuration with <paramref name="file"/>, in one transaction: zones and holidays not in the file
    /// are deleted, along with every running hold and boost. The heating's on/off switch is kept as it is. Sensors and
    /// actuators this database does not have are skipped and reported in <see cref="SettingsImportResult.Warnings"/>;
    /// ones the file does not mention are left alone.
    /// </summary>
    /// <param name="file">The configuration to import.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What changed, and what was left out.</returns>
    /// <exception cref="ErrorReporting.ValidationException">The file does not make sense; nothing was changed.</exception>
    Task<SettingsImportResult> ImportAsync(SettingsFile file, CancellationToken cancellationToken = default);
}
