using Persistence.Entities;

namespace Heating;

/// <summary>
/// Works out a zone's target. The first that applies wins: heating off (the frost floor), a manual hold or boost,
/// a holiday (one for the zone beats one for every zone, then the higher priority, then the later start), the
/// weekly program, and finally the Frost level.
/// </summary>
internal static class TargetResolver
{
    /// <summary>Works out the target of <paramref name="zone"/> at <paramref name="now"/>.</summary>
    /// <param name="settings">The heating settings.</param>
    /// <param name="levels">The shared temperature of each level.</param>
    /// <param name="zone">The zone, with its level temperatures, switch points and override loaded.</param>
    /// <param name="holidays">The holidays that may apply; others are skipped.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The target.</returns>
    public static ZoneTarget Resolve(
        HeatingSettings settings,
        IReadOnlyDictionary<HeatingLevel, decimal> levels,
        HeatingZone zone,
        IEnumerable<HeatingHoliday> holidays,
        DateTimeOffset now)
    {
        if (!settings.Enabled)
        {
            return new ZoneTarget(settings.FrostFloor, null, TargetSource.Off, Lead: true, Until: null);
        }

        if (zone.Override is { } manual && manual.Until > now)
        {
            return manual.Kind == HeatingOverrideKind.Hold && manual.Temperature is { } held
                ? new ZoneTarget(held, null, TargetSource.Hold, Lead: true, manual.Until)
                : new ZoneTarget(TemperatureOf(HeatingLevel.Comfort), HeatingLevel.Comfort, TargetSource.Boost, Lead: true, manual.Until);
        }

        var holiday = holidays
            .Where(h => h.Start <= now && now < h.End && (h.ZoneId is null || h.ZoneId == zone.Id))
            .OrderByDescending(h => h.ZoneId is not null)
            .ThenByDescending(h => h.Priority)
            .ThenByDescending(h => h.Start)
            .FirstOrDefault();
        if (holiday is not null)
        {
            return new ZoneTarget(TemperatureOf(holiday.Level), holiday.Level, TargetSource.Holiday, Lead: true, holiday.End);
        }

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var local = TimeZoneInfo.ConvertTime(now, timeZone).DateTime;
        if (Current(zone.SwitchPoints, local) is { } point)
        {
            var next = Next(zone.SwitchPoints, local);
            return new ZoneTarget(
                TemperatureOf(point.Level),
                point.Level,
                TargetSource.Program,
                point.Lead,
                next is null ? null : new DateTimeOffset(next.Value, timeZone.GetUtcOffset(next.Value)));
        }

        return new ZoneTarget(TemperatureOf(HeatingLevel.Frost), HeatingLevel.Frost, TargetSource.Default, Lead: false, Until: null);

        decimal TemperatureOf(HeatingLevel level) =>
            zone.LevelTemperatures.FirstOrDefault(l => l.Level == level)?.Temperature ?? levels[level];
    }

    /// <summary>Converts a day of the week to its flag.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The flag.</returns>
    public static WeekDays ToWeekDays(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => WeekDays.Monday,
        DayOfWeek.Tuesday => WeekDays.Tuesday,
        DayOfWeek.Wednesday => WeekDays.Wednesday,
        DayOfWeek.Thursday => WeekDays.Thursday,
        DayOfWeek.Friday => WeekDays.Friday,
        DayOfWeek.Saturday => WeekDays.Saturday,
        _ => WeekDays.Sunday,
    };

    /// <summary>The last point at or before <paramref name="local"/>, looking back up to a week.</summary>
    private static HeatingSwitchPoint? Current(IReadOnlyCollection<HeatingSwitchPoint> points, DateTime local)
    {
        var time = TimeOnly.FromDateTime(local);
        for (var daysBack = 0; daysBack <= 7; daysBack++)
        {
            var day = ToWeekDays(local.AddDays(-daysBack).DayOfWeek);
            var found = points
                .Where(p => p.Days.HasFlag(day) && (daysBack > 0 || p.Time <= time))
                .MaxBy(p => p.Time);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The local time of the first point after <paramref name="local"/>, looking ahead up to a week.</summary>
    private static DateTime? Next(IReadOnlyCollection<HeatingSwitchPoint> points, DateTime local)
    {
        var time = TimeOnly.FromDateTime(local);
        for (var daysAhead = 0; daysAhead <= 7; daysAhead++)
        {
            var date = local.Date.AddDays(daysAhead);
            var day = ToWeekDays(date.DayOfWeek);
            var found = points
                .Where(p => p.Days.HasFlag(day) && (daysAhead > 0 || p.Time > time))
                .MinBy(p => p.Time);
            if (found is not null)
            {
                return date.Add(found.Time.ToTimeSpan());
            }
        }

        return null;
    }
}
