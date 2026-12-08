using Persistence.Entities;

namespace Heating;

/// <summary>A holiday or away period.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">The name.</param>
/// <param name="Start">When it starts (inclusive).</param>
/// <param name="End">When it ends (exclusive).</param>
/// <param name="Level">The level the zones are held at.</param>
/// <param name="Priority">Which of two overlapping periods wins: the higher one.</param>
/// <param name="ZoneId">The zone it applies to; <c>null</c> for every zone.</param>
public sealed record HolidayInfo(
    int Id,
    string Name,
    DateTimeOffset Start,
    DateTimeOffset End,
    HeatingLevel Level,
    int Priority,
    int? ZoneId);
