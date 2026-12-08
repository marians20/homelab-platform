namespace Persistence.Entities;

/// <summary>
/// A period that replaces the weekly program, such as being away: from <see cref="Start"/> to <see cref="End"/>
/// the zone (or every zone) is held at <see cref="Level"/>.
/// </summary>
public sealed class HeatingHoliday
{
    public int Id { get; set; }

    /// <summary>Gets or sets the name, e.g. <c>Christmas at the mountains</c>.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets when it starts (inclusive).</summary>
    public DateTimeOffset Start { get; set; }

    /// <summary>Gets or sets when it ends (exclusive).</summary>
    public DateTimeOffset End { get; set; }

    public HeatingLevel Level { get; set; }

    /// <summary>Gets or sets which of two overlapping periods wins: the higher one.</summary>
    public int Priority { get; set; }

    /// <summary>Gets or sets the zone it applies to; <c>null</c> for every zone.</summary>
    public int? ZoneId { get; set; }
}
