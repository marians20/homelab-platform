using Persistence.Entities;

namespace Heating.Tests;

public sealed class TargetResolverTests
{
    private const WeekDays EveryDay = (WeekDays)127;

    // Wednesday 9 December 2026, 12:00 in Bucharest (UTC+2 in winter).
    private static readonly DateTimeOffset WednesdayNoon = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<HeatingLevel, decimal> Levels = new()
    {
        [HeatingLevel.Comfort] = 21m,
        [HeatingLevel.Eco] = 18m,
        [HeatingLevel.Night] = 17m,
        [HeatingLevel.Frost] = 7m,
    };

    private readonly HeatingSettings _settings = new() { Enabled = true, TimeZone = "Europe/Bucharest", FrostFloor = 5m };

    [Fact]
    public void With_heating_off_every_zone_is_kept_above_the_frost_floor_whatever_else_is_set()
    {
        _settings.Enabled = false;
        var zone = Zone(Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true));
        zone.Override = new HeatingOverride { Kind = HeatingOverrideKind.Hold, Temperature = 23m, Until = WednesdayNoon.AddHours(1) };

        var target = Resolve(zone, at: WednesdayNoon);

        Assert.Equal(new ZoneTarget(5m, null, TargetSource.Off, Lead: true, Until: null), target);
    }

    [Fact]
    public void A_hold_beats_holidays_and_the_program_and_makes_the_zone_lead()
    {
        var zone = Zone(Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Eco, lead: false));
        var until = WednesdayNoon.AddHours(2);
        zone.Override = new HeatingOverride { Kind = HeatingOverrideKind.Hold, Temperature = 22.5m, Until = until };

        var target = Resolve(zone, at: WednesdayNoon, Holiday(HeatingLevel.Frost, priority: 9));

        Assert.Equal(new ZoneTarget(22.5m, null, TargetSource.Hold, Lead: true, until), target);
    }

    [Fact]
    public void A_boost_aims_at_the_zones_comfort_temperature()
    {
        var zone = Zone();
        zone.LevelTemperatures.Add(new HeatingZoneLevel { Level = HeatingLevel.Comfort, Temperature = 20m });
        zone.Override = new HeatingOverride { Kind = HeatingOverrideKind.Boost, Until = WednesdayNoon.AddMinutes(30) };

        var target = Resolve(zone, at: WednesdayNoon);

        Assert.Equal(TargetSource.Boost, target.Source);
        Assert.Equal(20m, target.Temperature);
        Assert.True(target.Lead);
    }

    [Fact]
    public void An_override_that_has_ended_is_ignored()
    {
        var zone = Zone(Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Eco, lead: false));
        zone.Override = new HeatingOverride { Kind = HeatingOverrideKind.Hold, Temperature = 23m, Until = WednesdayNoon };

        Assert.Equal(TargetSource.Program, Resolve(zone, at: WednesdayNoon).Source);
    }

    [Fact]
    public void A_holiday_for_the_zone_beats_one_for_every_zone_even_with_a_lower_priority()
    {
        var zone = Zone(Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true));

        var target = Resolve(
            zone,
            at: WednesdayNoon,
            Holiday(HeatingLevel.Frost, priority: 5),
            Holiday(HeatingLevel.Eco, priority: 0, zoneId: zone.Id));

        Assert.Equal(new ZoneTarget(18m, HeatingLevel.Eco, TargetSource.Holiday, Lead: true, WednesdayNoon.AddDays(1)), target);
    }

    [Fact]
    public void Of_two_holidays_for_every_zone_the_higher_priority_wins()
    {
        var target = Resolve(
            Zone(),
            at: WednesdayNoon,
            Holiday(HeatingLevel.Night, priority: 1),
            Holiday(HeatingLevel.Frost, priority: 2),
            Holiday(HeatingLevel.Comfort, priority: 0));

        Assert.Equal(HeatingLevel.Frost, target.Level);
    }

    [Fact]
    public void A_holiday_for_another_zone_or_outside_its_period_does_not_apply()
    {
        var zone = Zone(Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true));
        var later = Holiday(HeatingLevel.Frost, priority: 0);
        later.Start = WednesdayNoon.AddMinutes(1);
        var ended = Holiday(HeatingLevel.Frost, priority: 0);
        ended.End = WednesdayNoon;

        var target = Resolve(zone, at: WednesdayNoon, Holiday(HeatingLevel.Frost, priority: 0, zoneId: 99), later, ended);

        Assert.Equal(TargetSource.Program, target.Source);
    }

    [Fact]
    public void The_program_holds_the_last_point_until_the_next_one_in_local_time()
    {
        var zone = Zone(
            Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true),
            Point(WeekDays.Wednesday, 8, 30, HeatingLevel.Eco, lead: false),
            Point(WeekDays.Wednesday, 17, 0, HeatingLevel.Comfort, lead: true));

        var target = Resolve(zone, at: WednesdayNoon);

        // 17:00 in Bucharest is 15:00 UTC.
        var until = new DateTimeOffset(2026, 12, 9, 17, 0, 0, TimeSpan.FromHours(2));
        Assert.Equal(new ZoneTarget(18m, HeatingLevel.Eco, TargetSource.Program, Lead: false, until), target);
    }

    [Fact]
    public void A_point_switches_at_its_exact_minute()
    {
        var zone = Zone(
            Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true),
            Point(WeekDays.Wednesday, 12, 0, HeatingLevel.Eco, lead: false));

        Assert.Equal(HeatingLevel.Eco, Resolve(zone, at: WednesdayNoon).Level);
        Assert.Equal(HeatingLevel.Comfort, Resolve(zone, at: WednesdayNoon.AddTicks(-1)).Level);
    }

    [Fact]
    public void The_evening_point_carries_on_past_midnight()
    {
        var zone = Zone(
            Point(WeekDays.Tuesday, 6, 0, HeatingLevel.Comfort, lead: true),
            Point(WeekDays.Tuesday, 22, 0, HeatingLevel.Night, lead: true),
            Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true));

        // 03:00 on Wednesday in Bucharest.
        var target = Resolve(zone, at: new DateTimeOffset(2026, 12, 9, 3, 0, 0, TimeSpan.FromHours(2)));

        Assert.Equal(HeatingLevel.Night, target.Level);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 6, 0, 0, TimeSpan.FromHours(2)), target.Until);
    }

    [Fact]
    public void A_program_set_for_one_day_wraps_around_the_week()
    {
        var zone = Zone(
            Point(WeekDays.Thursday, 7, 0, HeatingLevel.Comfort, lead: true),
            Point(WeekDays.Thursday, 23, 0, HeatingLevel.Eco, lead: false));

        var target = Resolve(zone, at: WednesdayNoon);

        Assert.Equal(HeatingLevel.Eco, target.Level);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 7, 0, 0, TimeSpan.FromHours(2)), target.Until);
    }

    [Fact]
    public void A_single_point_on_today_later_than_now_still_applies_from_last_week()
    {
        var zone = Zone(Point(WeekDays.Wednesday, 18, 0, HeatingLevel.Eco, lead: true));

        var target = Resolve(zone, at: WednesdayNoon);

        Assert.Equal(HeatingLevel.Eco, target.Level);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.FromHours(2)), target.Until);
    }

    [Fact]
    public void A_zone_without_a_program_sits_at_frost_and_does_not_lead()
    {
        Assert.Equal(
            new ZoneTarget(7m, HeatingLevel.Frost, TargetSource.Default, Lead: false, Until: null),
            Resolve(Zone(), at: WednesdayNoon));
    }

    [Fact]
    public void A_zone_level_temperature_replaces_the_shared_one()
    {
        var zone = Zone(Point(WeekDays.Wednesday, 6, 0, HeatingLevel.Comfort, lead: true));
        zone.LevelTemperatures.Add(new HeatingZoneLevel { Level = HeatingLevel.Comfort, Temperature = 19.5m });

        Assert.Equal(19.5m, Resolve(zone, at: WednesdayNoon).Temperature);
    }

    [Fact]
    public void Times_follow_the_daylight_saving_change()
    {
        var zone = Zone(Point(EveryDay, 7, 0, HeatingLevel.Comfort, lead: true), Point(EveryDay, 22, 0, HeatingLevel.Night, lead: true));

        // Summer: 07:00 in Bucharest is 04:00 UTC.
        var summer = Resolve(zone, at: new DateTimeOffset(2026, 7, 1, 4, 0, 0, TimeSpan.Zero));
        var justBefore = Resolve(zone, at: new DateTimeOffset(2026, 7, 1, 3, 59, 0, TimeSpan.Zero));

        Assert.Equal(HeatingLevel.Comfort, summer.Level);
        Assert.Equal(HeatingLevel.Night, justBefore.Level);
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 22, 0, 0, TimeSpan.FromHours(3)), summer.Until);
    }

    private static HeatingZone Zone(params HeatingSwitchPoint[] points) =>
        new() { Id = 1, Name = "Living Room", MinimumTemperature = 16m, SwitchPoints = [.. points] };

    private static HeatingSwitchPoint Point(WeekDays days, int hour, int minute, HeatingLevel level, bool lead) =>
        new() { Days = days, Time = new TimeOnly(hour, minute), Level = level, Lead = lead };

    private static HeatingHoliday Holiday(HeatingLevel level, int priority, int? zoneId = null) =>
        new()
        {
            Name = "Away",
            Start = WednesdayNoon.AddDays(-1),
            End = WednesdayNoon.AddDays(1),
            Level = level,
            Priority = priority,
            ZoneId = zoneId,
        };

    private ZoneTarget Resolve(HeatingZone zone, DateTimeOffset at, params HeatingHoliday[] holidays) =>
        TargetResolver.Resolve(_settings, Levels, zone, holidays, at);
}
