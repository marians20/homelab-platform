namespace HomeAssistantBridge.Abstractions;

/// <summary>The state of a switch (relay, plug…).</summary>
public enum SwitchState
{
    /// <summary>The switch is off.</summary>
    Off,

    /// <summary>The switch is on.</summary>
    On,

    /// <summary>The source reports the switch as offline.</summary>
    Unavailable,

    /// <summary>The source has no known state, or reports one this platform does not understand.</summary>
    Unknown,
}
