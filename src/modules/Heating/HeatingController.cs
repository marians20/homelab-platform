using HomeAssistantBridge.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Heating;

/// <summary>
/// One run of the heating controller: reads the zones' temperatures, works out their targets, decides the boiler and
/// switches its relay when needed, then saves what it saw and why.
/// </summary>
/// <remarks>
/// While heating is enabled the controller owns the relay and sets it back if someone switches it by hand. While
/// heating is off it leaves the relay alone, unless a zone falls below the frost floor; it then turns the boiler on,
/// and off again once that zone is warm.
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

        var reason = await DriveBoilerAsync(db, settings, status, decision, cancellationToken);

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
            row.EvaluatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Sets the relay to the decision if the controller owns it now. Returns the reason to save.</summary>
    private async Task<string> DriveBoilerAsync(
        HomelabDbContext db,
        HeatingSettings settings,
        HeatingStatus status,
        BoilerDecision decision,
        CancellationToken cancellationToken)
    {
        if (!settings.Enabled && !decision.On && !status.BoilerOn)
        {
            return "Heating is off: the boiler is left alone unless a zone falls below the frost floor.";
        }

        var boiler = await FindBoilerAsync(db, settings, cancellationToken);
        if (boiler is null)
        {
            logger.LogWarning("Heating wants the boiler {State}, but no actuator is the boiler", decision.On ? "on" : "off");
            return "No boiler: mark an actuator as Boiler, or set it in the heating settings.";
        }

        var states = await switches.GetStatesAsync([boiler.EntityId], cancellationToken);
        var actual = states.GetValueOrDefault(boiler.EntityId, SwitchState.Unknown);
        var wanted = decision.On ? SwitchState.On : SwitchState.Off;
        if (actual == wanted)
        {
            if (status.BoilerOn != decision.On)
            {
                logger.LogInformation("Boiler {Boiler} is already {State}. {Reason}", boiler.LogicalId, wanted, decision.Reason);
            }

            return decision.Reason;
        }

        if (status.BoilerOn == decision.On)
        {
            logger.LogWarning("Boiler {Boiler} was {Actual}; setting it back {Wanted}. {Reason}", boiler.LogicalId, actual, wanted, decision.Reason);
        }

        var result = await switches.SetAsync(boiler.EntityId, decision.On, cancellationToken);
        logger.LogInformation(
            "Boiler {Boiler} ({EntityId}) turned {Wanted}, Home Assistant reports {State}. {Reason}",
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
            logger.LogWarning("More than one actuator is a Boiler; set the boiler in the heating settings");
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
