using ErrorReporting;
using Heating;
using Persistence.Entities;
using HeatingError = Heating.Errors.Error;

namespace Api.Tests;

public sealed class FakeHeatingSetup : IHeatingSetup
{
    public HeatingSettingsInfo Settings { get; set; } =
        new(false, null, "Europe/Bucharest", 5m, 0.3m, 0.2m, 5, 5, 0.5m, 1.5m, 240, 240);

    public Dictionary<HeatingLevel, decimal> Levels { get; } = [];

    public List<ZoneTargetInfo> Targets { get; } = [];

    public HeatingStatusInfo Status { get; set; } = new(false, false, "The controller has not run yet.", null, null, []);

    public Task<HeatingSettingsInfo> GetSettingsAsync(CancellationToken cancellationToken = default) => Task.FromResult(Settings);

    public Task<HeatingSettingsInfo> UpdateSettingsAsync(HeatingSettingsInfo settings, CancellationToken cancellationToken = default)
    {
        Settings = settings;
        return Task.FromResult(settings);
    }

    public Task<HeatingSettingsInfo> SetEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        Settings = Settings with { Enabled = enabled };
        return Task.FromResult(Settings);
    }

    public Task<IReadOnlyDictionary<HeatingLevel, decimal>> GetLevelsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<HeatingLevel, decimal>>(Levels);

    public Task<IReadOnlyDictionary<HeatingLevel, decimal>> SetLevelsAsync(
        IReadOnlyDictionary<HeatingLevel, decimal> temperatures,
        CancellationToken cancellationToken = default)
    {
        foreach (var (level, temperature) in temperatures)
        {
            Levels[level] = temperature;
        }

        return GetLevelsAsync(cancellationToken);
    }

    public Task<IReadOnlyList<ZoneTargetInfo>> GetTargetsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ZoneTargetInfo>>(Targets);

    public Task<HeatingStatusInfo> GetStatusAsync(CancellationToken cancellationToken = default) => Task.FromResult(Status);
}

/// <summary>Zones in memory. A zone named <c>Taken</c> is refused as a duplicate.</summary>
public sealed class FakeHeatingZones : IHeatingZones
{
    public List<ZoneInfo> Zones { get; } = [];

    public List<ZoneDefinition> Created { get; } = [];

    public Task<IReadOnlyList<ZoneInfo>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ZoneInfo>>(Zones);

    public Task<ZoneInfo> GetAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult(Find(id));

    public Task<ZoneInfo> CreateAsync(ZoneDefinition zone, CancellationToken cancellationToken = default)
    {
        if (zone.Name == "Taken")
        {
            throw new ValidationException(HeatingError.ZoneNameTaken.Code, HeatingError.ZoneNameTaken.Format("Taken"));
        }

        Created.Add(zone);
        var created = new ZoneInfo(Zones.Count + 1, zone.Name, zone.MinimumTemperature, zone.SensorIds ?? [], new Dictionary<HeatingLevel, decimal>(), [], null, zone.ValveIds ?? []);
        Zones.Add(created);
        return Task.FromResult(created);
    }

    public Task<ZoneInfo> UpdateAsync(int id, ZoneDefinition zone, CancellationToken cancellationToken = default) =>
        Task.FromResult(Replace(id, z => z with { Name = zone.Name, MinimumTemperature = zone.MinimumTemperature }));

    public Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        Zones.Remove(Find(id));
        return Task.CompletedTask;
    }

    public Task<ZoneInfo> SetProgramAsync(int id, IReadOnlyList<SwitchPointInfo> program, CancellationToken cancellationToken = default) =>
        Task.FromResult(Replace(id, z => z with { Program = program }));

    public Task<ZoneInfo> HoldAsync(int id, HoldRequest hold, CancellationToken cancellationToken = default) =>
        Task.FromResult(Replace(id, z => z with { Override = new OverrideInfo(HeatingOverrideKind.Hold, hold.Temperature, hold.Until) }));

    public Task<ZoneInfo> BoostAsync(int id, BoostRequest boost, CancellationToken cancellationToken = default) =>
        Task.FromResult(Replace(id, z => z with { Override = new OverrideInfo(HeatingOverrideKind.Boost, null, FakeActuatorCatalog.Seen.AddMinutes(boost.Minutes)) }));

    public Task<ZoneInfo> ClearOverrideAsync(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Replace(id, z => z with { Override = null }));

    private ZoneInfo Find(int id) => Zones.SingleOrDefault(z => z.Id == id) ?? throw new NotFoundException(HeatingError.ZoneNotFound.Code, HeatingError.ZoneNotFound.Format(id));

    private ZoneInfo Replace(int id, Func<ZoneInfo, ZoneInfo> change)
    {
        var index = Zones.IndexOf(Find(id));
        Zones[index] = change(Zones[index]);
        return Zones[index];
    }
}

public sealed class FakeHeatingHolidays : IHeatingHolidays
{
    public List<HolidayInfo> Holidays { get; } = [];

    public Task<IReadOnlyList<HolidayInfo>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<HolidayInfo>>(Holidays);

    public Task<HolidayInfo> CreateAsync(HolidayDefinition holiday, CancellationToken cancellationToken = default)
    {
        var created = new HolidayInfo(Holidays.Count + 1, holiday.Name, holiday.Start, holiday.End, holiday.Level, holiday.Priority, holiday.ZoneId);
        Holidays.Add(created);
        return Task.FromResult(created);
    }

    public Task<HolidayInfo> UpdateAsync(int id, HolidayDefinition holiday, CancellationToken cancellationToken = default) =>
        throw HolidayNotFound(id);

    public Task DeleteAsync(int id, CancellationToken cancellationToken = default) =>
        throw HolidayNotFound(id);

    private static NotFoundException HolidayNotFound(int id) => new(HeatingError.HolidayNotFound.Code, HeatingError.HolidayNotFound.Format(id));
}

public sealed class FakeSettingsTransfer : ISettingsTransfer
{
    public SettingsFile? Exported { get; set; }

    public List<SettingsFile> Imported { get; } = [];

    public Task<SettingsFile> ExportAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Exported ?? throw new InvalidOperationException("Set Exported first."));

    public Task<SettingsImportResult> ImportAsync(SettingsFile file, CancellationToken cancellationToken = default)
    {
        if (file.Version != SettingsFile.CurrentVersion)
        {
            throw new ValidationException(
                HeatingError.SettingsFileVersion.Code, HeatingError.SettingsFileVersion.Format(file.Version, SettingsFile.CurrentVersion));
        }

        Imported.Add(file);
        return Task.FromResult(new SettingsImportResult(file.Zones.Count, file.Holidays.Count, file.Sensors.Count, file.Actuators.Count, ["The sensor 'attic' is not here: it was skipped."]));
    }
}
