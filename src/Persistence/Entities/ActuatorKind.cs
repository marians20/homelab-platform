namespace Persistence.Entities;

/// <summary>What an actuator drives. Stored by name.</summary>
public enum ActuatorKind
{
    /// <summary>The heating boiler (centrala termica) relay.</summary>
    Boiler,

    /// <summary>A zone valve (electrovalve): opens a heating zone's circuit while the zone asks for heat.</summary>
    Valve,
}
