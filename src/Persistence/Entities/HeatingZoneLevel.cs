namespace Persistence.Entities;

/// <summary>A zone's own temperature for a level, in place of the shared one.</summary>
public sealed class HeatingZoneLevel
{
    public int ZoneId { get; set; }

    public HeatingLevel Level { get; set; }

    /// <summary>Gets or sets the target, in °C.</summary>
    public decimal Temperature { get; set; }
}
