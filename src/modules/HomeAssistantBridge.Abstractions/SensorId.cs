namespace HomeAssistantBridge.Abstractions;

/// <summary>
/// Logical, application-level identifier of a sensor (e.g. <c>living-room.temperature</c>).
/// The adapter maps it to a concrete source entity via configuration, so the core never
/// depends on Home Assistant entity ids.
/// </summary>
public readonly record struct SensorId
{
    public SensorId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public string Value { get; }

    public override string ToString() => Value;

    public static implicit operator SensorId(string value) => new(value);
}
