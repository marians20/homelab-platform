namespace Persistence.Entities;

/// <summary>A manual hold or boost of a zone, until a given time. A zone has at most one.</summary>
public sealed class HeatingOverride
{
    public int ZoneId { get; set; }

    public HeatingOverrideKind Kind { get; set; }

    /// <summary>Gets or sets the temperature, in °C, a hold keeps; <c>null</c> for a boost.</summary>
    public decimal? Temperature { get; set; }

    /// <summary>Gets or sets when it ends.</summary>
    public DateTimeOffset Until { get; set; }

    /// <summary>Gets or sets when it was set.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
