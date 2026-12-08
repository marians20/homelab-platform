namespace Persistence.Entities;

/// <summary>
/// One entry of a zone's weekly program: on the given days, at the given time, the zone switches to a level, which
/// holds until the zone's next switching point, across midnight if need be.
/// </summary>
public sealed class HeatingSwitchPoint
{
    public int Id { get; set; }

    public int ZoneId { get; set; }

    /// <summary>Gets or sets the days the point applies to.</summary>
    public WeekDays Days { get; set; }

    /// <summary>Gets or sets the local time it switches at.</summary>
    public TimeOnly Time { get; set; }

    /// <summary>Gets or sets the level it switches to.</summary>
    public HeatingLevel Level { get; set; }

    /// <summary>Gets or sets a value indicating whether the zone decides when the boiler runs until the next point.</summary>
    public bool Lead { get; set; }
}
