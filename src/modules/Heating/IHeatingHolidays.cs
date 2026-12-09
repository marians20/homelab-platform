namespace Heating;

/// <summary>Holidays and away periods, which replace the weekly programs while they last.</summary>
public interface IHeatingHolidays
{
    /// <summary>Lists the holidays that have not ended, ordered by start.</summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The holidays.</returns>
    Task<IReadOnlyList<HolidayInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds a holiday.</summary>
    /// <param name="holiday">What it is.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The new holiday.</returns>
    /// <exception cref="ErrorReporting.ValidationException">It ends before it starts, or its zone is unknown.</exception>
    Task<HolidayInfo> CreateAsync(HolidayDefinition holiday, CancellationToken cancellationToken = default);

    /// <summary>Replaces a holiday.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="holiday">What it is now.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The holiday.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No holiday has that id.</exception>
    /// <exception cref="ErrorReporting.ValidationException">It ends before it starts, or its zone is unknown.</exception>
    Task<HolidayInfo> UpdateAsync(int id, HolidayDefinition holiday, CancellationToken cancellationToken = default);

    /// <summary>Deletes a holiday.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when it is deleted.</returns>
    /// <exception cref="ErrorReporting.NotFoundException">No holiday has that id.</exception>
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
}
