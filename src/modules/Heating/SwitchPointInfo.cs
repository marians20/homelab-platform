using Persistence.Entities;

namespace Heating;

/// <summary>One entry of a weekly program: on these days, at this local time, the zone switches to a level.</summary>
/// <param name="Days">The days it applies to.</param>
/// <param name="Time">The local time, e.g. <c>06:30</c>.</param>
/// <param name="Level">The level it switches to.</param>
/// <param name="Lead">Whether the zone decides when the boiler runs until its next point.</param>
public sealed record SwitchPointInfo(IReadOnlyList<DayOfWeek> Days, TimeOnly Time, HeatingLevel Level, bool Lead);
