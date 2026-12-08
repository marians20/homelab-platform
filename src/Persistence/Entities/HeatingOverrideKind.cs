namespace Persistence.Entities;

/// <summary>What a manual override does. Stored by name.</summary>
public enum HeatingOverrideKind
{
    /// <summary>Holds the zone at a set temperature.</summary>
    Hold,

    /// <summary>Heats the zone for a while, whatever its temperature.</summary>
    Boost,
}
