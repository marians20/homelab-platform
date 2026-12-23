using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Heating;

/// <summary>
/// One run of the heating controller: reads the zones' temperatures, works out their targets, decides the boiler and
/// the zones' valves and switches them when needed, then saves what it saw and why.
/// </summary>
/// <remarks>
/// While heating is enabled the controller owns the relay and the valves, and sets them back if someone switches them
/// by hand. While heating is off it leaves them alone, unless a zone falls below the frost floor; it then turns the
/// boiler on with that zone's valves open, and off again once that zone is warm.
/// </remarks>
internal sealed class HeatingController(
    IDbContextFactory<HomelabDbContext> dbFactory,
    ISensorReader sensors,
    ISwitchController switches,
    TimeProvider time,
    ILogger<HeatingController> logger)
{
    /// <summary>Runs the controller once.</summary>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when the run is saved.</returns>
    /// <exception cref="SensorReadException">Home Assistant could not be read or the relay could not be set; nothing is saved.</exception>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var settings = await db.SettingsAsync(cancellationToken);
        var levels = await db.LevelsAsync(cancellationToken);
        var holidays = await db.HeatingHolidays.AsNoTracking().Where(h => h.Start <= now && h.End > now).ToListAsync(cancellationToken);
        var zones = await db.ZonesWithSchedule().AsNoTracking().OrderBy(z => z.Name).ToListAsync(cancellationToken);
        var zoneStatuses = await db.HeatingZoneStatuses.ToDictionaryAsync(s => s.ZoneId, cancellationToken);
        var status = await db.HeatingStatus.SingleAsync(cancellationToken);

        var temperatures = await ReadTemperaturesAsync(zones, settings, now, cancellationToken);
        var inputs = zones
            .Select(z => new ZoneInput(
                z.Id,
                z.Name,
                z.MinimumTemperature,
                TargetResolver.Resolve(settings, levels, z, holidays, now),
                temperatures.GetValueOrDefault(z.Id),
                zoneStatuses.GetValueOrDefault(z.Id)?.LeadDemand ?? false,
                zoneStatuses.GetValueOrDefault(z.Id)?.GuardDemand ?? false))
            .ToList();
        var decision = BoilerDecision.Decide(settings, inputs, status.BoilerOn, status.LastSwitchedAt, now);

        var (reason, valvesOpen) = await DriveAsync(db, zones, settings, status, decision, cancellationToken);

        if (status.BoilerOn != decision.On)
        {
            status.LastSwitchedAt = now;
        }

        status.BoilerOn = decision.On;
        status.Reason = reason;
        status.EvaluatedAt = now;
        foreach (var (input, demand) in inputs.Zip(decision.Zones))
        {
            if (!zoneStatuses.TryGetValue(input.ZoneId, out var row))
            {
                row = new HeatingZoneStatus { ZoneId = input.ZoneId, TargetSource = string.Empty };
                db.HeatingZoneStatuses.Add(row);
            }

            row.Temperature = input.Temperature;
            row.TargetTemperature = input.Target.Temperature;
            row.TargetSource = input.Target.Source.ToString();
            row.Level = input.Target.Level;
            row.Lead = input.Target.Lead;
            row.LeadDemand = demand.LeadDemand;
            row.GuardDemand = demand.GuardDemand;
            row.ValvesOpen = valvesOpen.TryGetValue(input.ZoneId, out var open) ? open : null;
            row.EvaluatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Sets the valves and the relay to the decision if the controller owns them now: the valves to open first, then
    /// the boiler, then the valves to close, so the boiler is never on against valves it just closed. Returns the
    /// reason to save and, for each zone with valves, whether they are all open.
    /// </summary>
    private async Task<(string Reason, Dictionary<int, bool> ValvesOpen)> DriveAsync(
        HomelabDbContext db,
        IReadOnlyList<HeatingZone> zones,
        HeatingSettings settings,
        HeatingStatus status,
        BoilerDecision decision,
        CancellationToken cancellationToken)
    {
        if (!settings.Enabled && !decision.On && !status.BoilerOn)
        {
            return ("Heating is off: the boiler and the valves are left alone unless a zone falls below the frost floor.", []);
        }

        var boiler = await FindBoilerAsync(db, settings, cancellationToken);

        // A valve gone from Home Assistant cannot be switched, and the boiler is never a valve.
        var zoneValves = zones
            .Select(z => (Zone: z, Valves: z.Valves.Where(v => !v.Missing && v.Id != boiler?.Id).ToList()))
            .ToList();
        var valves = zoneValves.SelectMany(z => z.Valves).DistinctBy(v => v.Id).ToList();

        var entityIds = valves.Select(v => v.EntityId).ToList();
        if (boiler is not null)
        {
            entityIds.Add(boiler.EntityId);
        }

        var states = entityIds.Count == 0
            ? new Dictionary<string, SwitchState>()
            : await switches.GetStatesAsync(entityIds, cancellationToken);
        SwitchState StateOf(Actuator actuator) => states.GetValueOrDefault(actuator.EntityId, SwitchState.Unknown);

        var valveDecision = ValveDecision.Decide(
            zoneValves.Select(z => new ZoneValves(z.Zone.Id, z.Valves.Select(v => v.LogicalId).ToList())).ToList(),
            decision.Zones,
            decision.On,
            valves.Where(v => StateOf(v) == SwitchState.On).Select(v => v.LogicalId).ToHashSet(StringComparer.Ordinal));
        if (valveDecision.KeptForFlow)
        {
            logger.ValvesKeptOpenForFlow(valveDecision.Open);
        }

        var asking = decision.Zones.Where(d => d.LeadDemand || d.GuardDemand).Select(d => d.ZoneId).ToHashSet();
        string Why(Actuator valve, bool open)
        {
            var zonesAsking = zoneValves.Where(z => asking.Contains(z.Zone.Id) && z.Valves.Contains(valve)).Select(z => z.Zone.Name).ToList();
            return (open, zonesAsking.Count) switch
            {
                (true, 0) => "No zone asks for heat, but the boiler is on and needs an open circuit",
                (true, 1) => $"{zonesAsking[0]} asks for heat",
                (true, _) => $"{string.Join(", ", zonesAsking)} ask for heat",
                _ => "No zone of this valve asks for heat",
            };
        }

        foreach (var valve in valves.Where(v => valveDecision.Open.Contains(v.LogicalId) && StateOf(v) != SwitchState.On))
        {
            await SwitchValveAsync(valve, true, Why(valve, true), cancellationToken);
        }

        var reason = await DriveBoilerAsync(boiler, boiler is null ? SwitchState.Unknown : StateOf(boiler), status, decision, cancellationToken);

        foreach (var valve in valves.Where(v => !valveDecision.Open.Contains(v.LogicalId) && StateOf(v) != SwitchState.Off))
        {
            await SwitchValveAsync(valve, false, Why(valve, false), cancellationToken);
        }

        var valvesOpen = zoneValves
            .Where(z => z.Valves.Count > 0)
            .ToDictionary(z => z.Zone.Id, z => z.Valves.All(v => valveDecision.Open.Contains(v.LogicalId)));
        return (reason, valvesOpen);
    }

    private async Task SwitchValveAsync(Actuator valve, bool open, string reason, CancellationToken cancellationToken)
    {
        var result = await switches.SetAsync(valve.EntityId, open, cancellationToken);
        logger.ValveSwitched(valve.LogicalId, valve.EntityId, open ? SwitchState.On : SwitchState.Off, result, reason);
    }

    /// <summary>Sets the relay to the decision. Returns the reason to save.</summary>
    private async Task<string> DriveBoilerAsync(
        Actuator? boiler,
        SwitchState actual,
        HeatingStatus status,
        BoilerDecision decision,
        CancellationToken cancellationToken)
    {
        if (boiler is null)
        {
            logger.NoBoiler(decision.On ? "on" : "off");
            return "No boiler: mark an actuator as Boiler, or set it in the heating settings.";
        }

        var wanted = decision.On ? SwitchState.On : SwitchState.Off;
        if (actual == wanted)
        {
            if (status.BoilerOn != decision.On)
            {
                logger.BoilerAlreadySet(boiler.LogicalId, wanted, decision.Reason);
            }

            return decision.Reason;
        }

        if (status.BoilerOn == decision.On)
        {
            logger.BoilerSetBack(boiler.LogicalId, actual, wanted, decision.Reason);
        }

        var result = await switches.SetAsync(boiler.EntityId, decision.On, cancellationToken);
        logger.BoilerSwitched(
            boiler.LogicalId,
            boiler.EntityId,
            wanted,
            result,
            decision.Reason);
        return decision.Reason;
    }

    /// <summary>The actuator set in the settings, else the only one whose kind is Boiler.</summary>
    private async Task<Actuator?> FindBoilerAsync(HomelabDbContext db, HeatingSettings settings, CancellationToken cancellationToken)
    {
        var candidates = await db.Actuators.AsNoTracking()
            .Where(a => !a.Missing && (settings.BoilerActuatorId == null
                ? a.Kind == ActuatorKind.Boiler
                : a.LogicalId == settings.BoilerActuatorId))
            .Take(2)
            .ToListAsync(cancellationToken);
        if (candidates.Count > 1)
        {
            logger.SeveralBoilers();
            return null;
        }

        return candidates.SingleOrDefault();
    }

    /// <summary>The average of each zone's usable readings: present, OK, numeric, and not older than the stale limit.</summary>
    private async Task<Dictionary<int, decimal>> ReadTemperaturesAsync(
        IReadOnlyList<HeatingZone> zones,
        HeatingSettings settings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // A sensor gone from Home Assistant would fail the whole read, so it is left out.
        var ids = zones.SelectMany(z => z.Sensors).Where(s => !s.Missing).Select(s => s.LogicalId).Distinct(StringComparer.Ordinal).ToList();
        var readings = (await sensors.GetManyAsync(ids.Select(id => new SensorId(id)), cancellationToken))
            .Where(r => r.Status == SensorStatus.Ok
                && r.NumericValue is not null
                && now - r.LastUpdated <= TimeSpan.FromMinutes(settings.StaleAfterMinutes))
            .ToDictionary(r => r.Id.Value, r => Math.Round((decimal)r.NumericValue!.Value, 2), StringComparer.Ordinal);

        var temperatures = new Dictionary<int, decimal>();
        foreach (var zone in zones)
        {
            var values = zone.Sensors.Where(s => readings.ContainsKey(s.LogicalId)).Select(s => readings[s.LogicalId]).ToList();
            if (values.Count > 0)
            {
                temperatures[zone.Id] = Math.Round(values.Average(), 2);
            }
        }

        return temperatures;
    }
}
