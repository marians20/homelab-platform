namespace HomeAssistantBridge.Abstractions;

public enum SensorStatus
{
    /// <summary>The sensor reported a value.</summary>
    Ok,

    /// <summary>The source reports the sensor as offline/unreachable.</summary>
    Unavailable,

    /// <summary>The source has no known value for the sensor yet.</summary>
    Unknown,
}
