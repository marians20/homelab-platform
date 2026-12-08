namespace Persistence.Entities;

/// <summary>An execution element: a Home Assistant switch the platform can turn on and off, found by discovery.</summary>
public sealed class Actuator
{
    public int Id { get; set; }

    /// <summary>Gets or sets the id the platform uses, e.g. <c>centrala</c>. Unique.</summary>
    public required string LogicalId { get; set; }

    /// <summary>Gets or sets the Home Assistant entity id, e.g. <c>switch.centrala</c>. Unique.</summary>
    public required string EntityId { get; set; }

    /// <summary>Gets or sets the name Home Assistant shows.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the Home Assistant area of the switch's device, if any.</summary>
    public string? Area { get; set; }

    /// <summary>Gets or sets what the switch drives; <c>null</c> until someone says.</summary>
    public ActuatorKind? Kind { get; set; }

    /// <summary>Gets or sets a value indicating whether the last discovery did not find the switch in Home Assistant.</summary>
    public bool Missing { get; set; }

    /// <summary>Gets or sets when discovery first found the switch.</summary>
    public DateTimeOffset FirstSeenAt { get; set; }

    /// <summary>Gets or sets when discovery last found the switch.</summary>
    public DateTimeOffset LastSeenAt { get; set; }
}
