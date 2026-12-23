namespace Heating;

/// <summary>The heating zones, their weekly programs, and manual holds and boosts.</summary>
public interface IHeatingZones
{
    /// <summary>Lists the zones, ordered by name.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zones.</returns>
    Task<IReadOnlyList<ZoneInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads one zone.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    Task<ZoneInfo> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Adds a zone, with an empty program.</summary>
    /// <param name="zone">What the zone is.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The new zone.</returns>
    /// <exception cref="ErrorReporting.ValidationException">The name is taken, a sensor or valve is unknown, a valve is the boiler, or a temperature is out of range.</exception>
    Task<ZoneInfo> CreateAsync(ZoneDefinition zone, CancellationToken cancellationToken = default);

    /// <summary>Changes a zone's name, minimum, sensors, level temperatures and valves. Its program and override are kept.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="zone">What the zone is now.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    /// <exception cref="ErrorReporting.ValidationException">The name is taken, a sensor or valve is unknown, a valve is the boiler, or a temperature is out of range.</exception>
    Task<ZoneInfo> UpdateAsync(int id, ZoneDefinition zone, CancellationToken cancellationToken = default);

    /// <summary>Deletes a zone, with its program, override and the holidays set for it alone.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when it is deleted.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Replaces a zone's weekly program.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="program">The switching points; empty to clear the program.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    /// <exception cref="ErrorReporting.ValidationException">A point has no days, or two points switch on the same day at the same time.</exception>
    Task<ZoneInfo> SetProgramAsync(int id, IReadOnlyList<SwitchPointInfo> program, CancellationToken cancellationToken = default);

    /// <summary>Holds a zone at a temperature until a given time, in place of any running hold or boost.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="hold">The temperature and the end.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    /// <exception cref="ErrorReporting.ValidationException">The end is not in the future.</exception>
    Task<ZoneInfo> HoldAsync(int id, HoldRequest hold, CancellationToken cancellationToken = default);

    /// <summary>Heats a zone for a while, in place of any running hold or boost.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="boost">How long.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    Task<ZoneInfo> BoostAsync(int id, BoostRequest boost, CancellationToken cancellationToken = default);

    /// <summary>Ends a zone's hold or boost, if it has one; the schedule takes over again.</summary>
    /// <param name="id">The zone's id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No zone has that id.</exception>
    Task<ZoneInfo> ClearOverrideAsync(int id, CancellationToken cancellationToken = default);
}
