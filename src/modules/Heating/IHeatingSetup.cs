using Persistence.Entities;

namespace Heating;

/// <summary>The heating's global settings, the temperatures of the levels, and what every zone aims for right now.</summary>
public interface IHeatingSetup
{
    /// <summary>Reads the settings.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The settings.</returns>
    Task<HeatingSettingsInfo> GetSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>Replaces the settings.</summary>
    /// <param name="settings">The new settings.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The settings as saved.</returns>
    /// <exception cref="ErrorReporting.ValidationException">The time zone or the boiler actuator is unknown.</exception>
    Task<HeatingSettingsInfo> UpdateSettingsAsync(HeatingSettingsInfo settings, CancellationToken cancellationToken = default);

    /// <summary>Turns the heating on or off, leaving the other settings as they are.</summary>
    /// <param name="enabled">Whether the schedule runs. Off, every zone is only kept above the frost floor.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The settings as saved.</returns>
    Task<HeatingSettingsInfo> SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Reads the temperature of every level.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The temperature, in °C, of each level.</returns>
    Task<IReadOnlyDictionary<HeatingLevel, decimal>> GetLevelsAsync(CancellationToken cancellationToken = default);

    /// <summary>Changes the temperature of the given levels; the others are kept.</summary>
    /// <param name="temperatures">The new temperature, in °C, of each level to change.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The temperature of every level.</returns>
    /// <exception cref="ErrorReporting.ValidationException">A temperature is out of range.</exception>
    Task<IReadOnlyDictionary<HeatingLevel, decimal>> SetLevelsAsync(
        IReadOnlyDictionary<HeatingLevel, decimal> temperatures,
        CancellationToken cancellationToken = default);

    /// <summary>Works out the target of every zone right now.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The targets, ordered by zone name.</returns>
    Task<IReadOnlyList<ZoneTargetInfo>> GetTargetsAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads what the controller last decided, and the zones as it saw them. Zones it has not seen yet are left out.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The status.</returns>
    Task<HeatingStatusInfo> GetStatusAsync(CancellationToken cancellationToken = default);
}
