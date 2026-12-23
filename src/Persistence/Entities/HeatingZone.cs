namespace Persistence.Entities;

/// <summary>A part of the home heated to one target, measured by one or more temperature sensors.</summary>
public sealed class HeatingZone
{
    public int Id { get; set; }

    /// <summary>Gets or sets the name, e.g. <c>Living Room</c>. Unique.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the temperature, in °C, below which the zone starts the boiler whatever the schedule says.</summary>
    public decimal MinimumTemperature { get; set; }

    /// <summary>Gets or sets the sensors whose average is the zone's temperature.</summary>
    public List<TemperatureSensor> Sensors { get; set; } = [];

    /// <summary>Gets or sets the valves that open while the zone asks for heat. Several zones may share a valve.</summary>
    public List<Actuator> Valves { get; set; } = [];

    /// <summary>Gets or sets the levels this zone heats to a temperature of its own.</summary>
    public List<HeatingZoneLevel> LevelTemperatures { get; set; } = [];

    /// <summary>Gets or sets the weekly program.</summary>
    public List<HeatingSwitchPoint> SwitchPoints { get; set; } = [];

    /// <summary>Gets or sets the manual hold or boost, if one was ever set; it may have ended.</summary>
    public HeatingOverride? Override { get; set; }
}
