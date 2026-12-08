using System.Globalization;
using Persistence.Entities;

namespace Heating;

/// <summary>A zone as the controller sees it on one run.</summary>
/// <param name="ZoneId">The zone's id.</param>
/// <param name="Name">The zone's name.</param>
/// <param name="Minimum">The zone's minimum temperature, in °C.</param>
/// <param name="Target">The zone's target now.</param>
/// <param name="Temperature">The zone's temperature, in °C; <c>null</c> when no sensor gave a usable reading.</param>
/// <param name="LeadDemand">Whether the zone asked for heat to reach its target on the previous run.</param>
/// <param name="GuardDemand">Whether the zone asked for heat because it was below its minimum on the previous run.</param>
internal sealed record ZoneInput(
    int ZoneId,
    string Name,
    decimal Minimum,
    ZoneTarget Target,
    decimal? Temperature,
    bool LeadDemand,
    bool GuardDemand);

/// <summary>What a zone asks for after this run.</summary>
internal sealed record ZoneDemand(int ZoneId, bool LeadDemand, bool GuardDemand);

/// <summary>Whether the boiler should be on, why, and what every zone asks for.</summary>
internal sealed record BoilerDecision(bool On, string Reason, IReadOnlyList<ZoneDemand> Zones)
{
    /// <summary>
    /// Decides the boiler from the zones.
    /// <list type="bullet">
    /// <item>A <b>leading</b> zone asks for heat once below target − <c>TurnOnBelow</c>, and keeps asking until above
    /// target + <c>TurnOffAbove</c>. A boost asks until target + <c>LeadCeiling</c>.</item>
    /// <item>Any zone (unless heating is off) asks for heat once below its <b>minimum</b>, and keeps asking until above
    /// minimum + <c>GuardMargin</c>; but not while a leading zone is at or above target + <c>LeadCeiling</c>.</item>
    /// <item>A zone without a usable reading asks for nothing.</item>
    /// <item>The boiler then keeps every switch for at least the minimum on or off time, and stops after the maximum
    /// run time.</item>
    /// </list>
    /// </summary>
    /// <param name="settings">The heating settings.</param>
    /// <param name="zones">The zones.</param>
    /// <param name="boilerOn">Whether the controller had the boiler on.</param>
    /// <param name="lastSwitchedAt">When the controller last switched the boiler, if ever.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The decision.</returns>
    public static BoilerDecision Decide(
        HeatingSettings settings,
        IReadOnlyList<ZoneInput> zones,
        bool boilerOn,
        DateTimeOffset? lastSwitchedAt,
        DateTimeOffset now)
    {
        var demands = zones.Select(z => Demand(settings, z)).ToList();
        var asking = zones.Zip(demands).ToList();

        var overheated = zones.FirstOrDefault(z =>
            z.Target.Lead && z.Temperature is { } t && t >= z.Target.Temperature + settings.LeadCeiling);
        var leader = asking.FirstOrDefault(x => x.Second.LeadDemand).First;
        var cold = asking.FirstOrDefault(x => x.Second.GuardDemand).First;

        var (want, why) = (leader, cold, overheated) switch
        {
            ({ } l, _, _) when l.Target.Source == TargetSource.Off =>
                (true, $"{l.Name} is {C(l.Temperature)}, below the frost floor {C(l.Target.Temperature)}"),
            ({ } l, _, _) when l.Target.Source == TargetSource.Boost =>
                (true, $"{l.Name} is boosted until {Local(settings, l.Target.Until):HH:mm}"),
            ({ } l, _, _) => (true, $"{l.Name} is {C(l.Temperature)}, heating to {C(l.Target.Temperature)}"),
            (null, { } c, null) => (true, $"{c.Name} is {C(c.Temperature)}, below its minimum {C(c.Minimum)}"),
            (null, { } c, { } o) =>
                (false, $"{c.Name} is below its minimum, but {o.Name} is already {C(o.Temperature)}"),
            _ => (false, "No zone needs heat"),
        };

        var sinceSwitch = lastSwitchedAt is { } last ? now - last : TimeSpan.MaxValue;
        var (on, reason) = (boilerOn, want) switch
        {
            (true, _) when sinceSwitch >= TimeSpan.FromMinutes(settings.MaximumRunMinutes) =>
                (false, $"Off: ran the maximum {settings.MaximumRunMinutes} min without a break"),
            (false, true) when sinceSwitch < TimeSpan.FromMinutes(settings.MinimumOffMinutes) =>
                (false, $"Off for the minimum off time, then on: {why}"),
            (true, false) when sinceSwitch < TimeSpan.FromMinutes(settings.MinimumOnMinutes) =>
                (true, $"On for the minimum on time, then off: {why}"),
            (_, true) => (true, $"On: {why}"),
            _ => (false, $"Off: {why}"),
        };

        return new BoilerDecision(on, reason, demands);
    }

    private static ZoneDemand Demand(HeatingSettings settings, ZoneInput zone)
    {
        if (zone.Temperature is not { } t)
        {
            return new ZoneDemand(zone.ZoneId, false, false);
        }

        var target = zone.Target.Temperature;
        var lead = zone.Target switch
        {
            { Source: TargetSource.Boost } => t < target + settings.LeadCeiling,
            { Lead: false } => false,
            _ when zone.LeadDemand => t < target + settings.TurnOffAbove,
            _ => t < target - settings.TurnOnBelow,
        };
        var guard = zone.Target.Source != TargetSource.Off
            && (zone.GuardDemand ? t < zone.Minimum + settings.GuardMargin : t < zone.Minimum);
        return new ZoneDemand(zone.ZoneId, lead, guard);
    }

    private static DateTimeOffset? Local(HeatingSettings settings, DateTimeOffset? time) =>
        time is { } t ? TimeZoneInfo.ConvertTime(t, TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone)) : null;

    private static string C(decimal? temperature) =>
        temperature is { } t ? string.Create(CultureInfo.InvariantCulture, $"{t:0.0} °C") : "unknown";
}
