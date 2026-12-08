namespace Persistence.Entities;

/// <summary>The temperature of a level for every zone that does not set its own.</summary>
public sealed class HeatingLevelTemperature
{
    public HeatingLevel Level { get; set; }

    /// <summary>Gets or sets the target, in °C.</summary>
    public decimal Temperature { get; set; }
}
