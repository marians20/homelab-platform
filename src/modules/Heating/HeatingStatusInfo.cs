namespace Heating;

/// <summary>What the heating controller last decided, and the zones as it saw them.</summary>
/// <param name="Enabled">Whether heating is on. Off, the controller only guards the frost floor.</param>
/// <param name="BoilerOn">Whether the controller wants the boiler on.</param>
/// <param name="Reason">Why, in words.</param>
/// <param name="LastSwitchedAt">When the controller last turned the boiler on or off.</param>
/// <param name="EvaluatedAt">When the controller last ran; <c>null</c> if it never has.</param>
/// <param name="Zones">The zones, ordered by name.</param>
public sealed record HeatingStatusInfo(
    bool Enabled,
    bool BoilerOn,
    string Reason,
    DateTimeOffset? LastSwitchedAt,
    DateTimeOffset? EvaluatedAt,
    IReadOnlyList<ZoneStatusInfo> Zones);
