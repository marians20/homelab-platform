namespace Persistence.Entities;

/// <summary>A named temperature level a schedule switches between. Stored by name.</summary>
public enum HeatingLevel
{
    /// <summary>Frost protection: the lowest level, used when nothing else applies.</summary>
    Frost,

    /// <summary>Sleeping.</summary>
    Night,

    /// <summary>Economy: nobody needs it warm.</summary>
    Eco,

    /// <summary>Someone is there and wants it warm.</summary>
    Comfort,
}
