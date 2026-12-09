using Persistence.Entities;

namespace Actuators;

/// <summary>
/// The execution elements: Home Assistant switches kept in the database, which the platform can turn on and off.
/// </summary>
public interface IActuatorCatalog
{
    /// <summary>
    /// Lists the switches of Home Assistant and brings the actuators in line: new switches are added without a kind,
    /// known ones are refreshed, and ones that are gone are flagged as missing, never deleted. Kinds are kept.
    /// </summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>What the run changed.</returns>
    /// <exception cref="HomeAssistantBridge.Abstractions.SensorReadException">Home Assistant could not be queried.</exception>
    Task<ActuatorDiscoveryResult> DiscoverAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists every actuator with its current state, ordered by area and name.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The actuators.</returns>
    /// <exception cref="HomeAssistantBridge.Abstractions.SensorReadException">The states could not be read.</exception>
    Task<IReadOnlyList<ActuatorInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Says what an actuator drives, e.g. that <c>centrala</c> is the boiler.</summary>
    /// <param name="id">The actuator's logical id.</param>
    /// <param name="kind">What it drives; <c>null</c> to clear it.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The actuator, with its current state.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No actuator has that id.</exception>
    Task<ActuatorInfo> SetKindAsync(string id, ActuatorKind? kind, CancellationToken cancellationToken = default);

    /// <summary>Turns an actuator on or off.</summary>
    /// <param name="id">The actuator's logical id.</param>
    /// <param name="on"><c>true</c> to turn it on, <c>false</c> to turn it off.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The actuator with the state Home Assistant reports right after the call.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No actuator has that id.</exception>
    /// <exception cref="HomeAssistantBridge.Abstractions.SensorReadException">The switch could not be set.</exception>
    Task<ActuatorInfo> SwitchAsync(string id, bool on, CancellationToken cancellationToken = default);
}
