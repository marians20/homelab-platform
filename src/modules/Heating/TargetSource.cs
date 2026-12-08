namespace Heating;

/// <summary>What decided a zone's target, highest priority first.</summary>
public enum TargetSource
{
    /// <summary>Heating is off: the zone is only kept above the frost floor.</summary>
    Off,

    /// <summary>A manual hold at a set temperature.</summary>
    Hold,

    /// <summary>A manual boost: the zone is heated until it ends.</summary>
    Boost,

    /// <summary>A holiday or away period.</summary>
    Holiday,

    /// <summary>The zone's weekly program.</summary>
    Program,

    /// <summary>Nothing applies: the zone has no program, so it sits at the Frost level.</summary>
    Default,
}
