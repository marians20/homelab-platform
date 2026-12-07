namespace Persistence.Entities;

/// <summary>A Home Assistant temperature sensor found by discovery.</summary>
public sealed class TemperatureSensor
{
    public int Id { get; set; }

    /// <summary>Gets or sets the id the platform uses, e.g. <c>kitchen-thermometer-temperature</c>. Unique.</summary>
    public required string LogicalId { get; set; }

    /// <summary>Gets or sets the Home Assistant entity id, e.g. <c>sensor.kitchen_thermometer_temperature</c>. Unique.</summary>
    public required string EntityId { get; set; }

    /// <summary>Gets or sets the name Home Assistant shows.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the Home Assistant area of the sensor's device, if any.</summary>
    public string? Area { get; set; }

    /// <summary>Gets or sets the unit, e.g. <c>°C</c>.</summary>
    public string? Unit { get; set; }

    /// <summary>Gets or sets a value indicating whether the Worker polls the sensor.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets a value indicating whether the last discovery did not find the sensor in Home Assistant.</summary>
    public bool Missing { get; set; }

    /// <summary>Gets or sets when discovery first found the sensor.</summary>
    public DateTimeOffset FirstSeenAt { get; set; }

    /// <summary>Gets or sets when discovery last found the sensor.</summary>
    public DateTimeOffset LastSeenAt { get; set; }
}
