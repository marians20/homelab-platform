namespace HomeAssistantBridge.Abstractions;

/// <summary>Reads and sets switch entities (<c>switch.*</c>): relays, plugs and the like.</summary>
/// <remarks>Failures surface as <see cref="SensorReadException"/>, like the other Home Assistant calls.</remarks>
public interface ISwitchController
{
    /// <summary>Reads the current state of the given switches, in one call to the source.</summary>
    /// <param name="entityIds">Switch entity ids, e.g. <c>switch.centrala</c>.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The state of each switch the source knows, keyed by entity id. Unknown entities are left out.</returns>
    /// <exception cref="SensorReadException">The source could not be read.</exception>
    Task<IReadOnlyDictionary<string, SwitchState>> GetStatesAsync(
        IReadOnlyCollection<string> entityIds,
        CancellationToken cancellationToken = default);

    /// <summary>Turns a switch on or off.</summary>
    /// <param name="entityId">The switch entity id, e.g. <c>switch.centrala</c>.</param>
    /// <param name="on"><c>true</c> to turn it on, <c>false</c> to turn it off.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// The state the source reports right after the call. A slow device may still report its previous state.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="entityId"/> is not a <c>switch.*</c> entity.</exception>
    /// <exception cref="SensorReadException">
    /// The call failed; <see cref="SensorReadFailure.NotFound"/> when the source does not know the switch.
    /// </exception>
    Task<SwitchState> SetAsync(string entityId, bool on, CancellationToken cancellationToken = default);
}
