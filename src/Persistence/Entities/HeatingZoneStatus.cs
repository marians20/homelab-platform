namespace Persistence.Entities;

/// <summary>A zone as the heating controller last saw it.</summary>
public sealed class HeatingZoneStatus
{
    public int ZoneId { get; set; }

    /// <summary>Gets or sets the average of the zone's usable readings, in °C; <c>null</c> when it has none.</summary>
    public decimal? Temperature { get; set; }

    /// <summary>Gets or sets the target, in °C.</summary>
    public decimal TargetTemperature { get; set; }

    /// <summary>Gets or sets what decided the target (Off, Hold, Boost, Holiday, Program, Default).</summary>
    public required string TargetSource { get; set; }

    /// <summary>Gets or sets the level the target comes from, if any.</summary>
    public HeatingLevel? Level { get; set; }

    /// <summary>Gets or sets a value indicating whether the zone led.</summary>
    public bool Lead { get; set; }

    /// <summary>Gets or sets a value indicating whether the zone asked for heat to reach its target.</summary>
    public bool LeadDemand { get; set; }

    /// <summary>Gets or sets a value indicating whether the zone asked for heat because it was below its minimum.</summary>
    public bool GuardDemand { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the controller wanted all of the zone's valves open; <c>null</c> when the
    /// zone has no valves, or the controller left them alone.
    /// </summary>
    public bool? ValvesOpen { get; set; }

    /// <summary>Gets or sets when the controller looked at the zone.</summary>
    public DateTimeOffset EvaluatedAt { get; set; }
}
