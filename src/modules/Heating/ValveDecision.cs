namespace Heating;

/// <summary>A zone's valves, by logical id: the ones the controller can switch (found, and not the boiler).</summary>
/// <param name="ZoneId">The zone's id.</param>
/// <param name="ValveIds">Its valves; empty when it has none.</param>
internal sealed record ZoneValves(int ZoneId, IReadOnlyList<string> ValveIds);

/// <summary>Which valves should be open after this run.</summary>
/// <param name="Open">The logical ids of the valves to open; every other valve is closed.</param>
/// <param name="KeptForFlow">
/// Whether no zone asked for heat through a valve, but the boiler runs, so valves were kept open for the water to flow.
/// </param>
internal sealed record ValveDecision(IReadOnlySet<string> Open, bool KeptForFlow)
{
    /// <summary>
    /// Decides the valves from what each zone asks for.
    /// <list type="bullet">
    /// <item>A valve is open while <b>any</b> zone it belongs to asks for heat (to reach its target or its minimum),
    /// and closed otherwise. Zones may share valves.</item>
    /// <item>The boiler never runs against closed valves: if it is on (e.g. for its minimum on time) and no valve
    /// would be open, while every zone has valves, the valves open now stay open; if none is, all of them open.</item>
    /// </list>
    /// </summary>
    /// <param name="zones">Every zone's valves.</param>
    /// <param name="demands">What every zone asks for, from <see cref="BoilerDecision"/>.</param>
    /// <param name="boilerOn">Whether the boiler is to be on.</param>
    /// <param name="openNow">The valves open now, as Home Assistant reports them.</param>
    /// <returns>The decision.</returns>
    public static ValveDecision Decide(
        IReadOnlyList<ZoneValves> zones,
        IReadOnlyList<ZoneDemand> demands,
        bool boilerOn,
        IReadOnlySet<string> openNow)
    {
        var asking = demands.Where(d => d.LeadDemand || d.GuardDemand).Select(d => d.ZoneId).ToHashSet();
        var open = zones
            .Where(z => asking.Contains(z.ZoneId))
            .SelectMany(z => z.ValveIds)
            .ToHashSet(StringComparer.Ordinal);

        var all = zones.SelectMany(z => z.ValveIds).ToHashSet(StringComparer.Ordinal);

        // A zone without valves is a circuit that is always open, so the water has somewhere to go.
        if (!boilerOn || open.Count > 0 || all.Count == 0 || zones.Any(z => z.ValveIds.Count == 0))
        {
            return new ValveDecision(open, false);
        }

        var kept = all.Where(openNow.Contains).ToHashSet(StringComparer.Ordinal);
        return new ValveDecision(kept.Count > 0 ? kept : all, true);
    }
}
