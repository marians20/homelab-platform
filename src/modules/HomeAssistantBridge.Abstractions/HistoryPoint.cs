namespace HomeAssistantBridge.Abstractions;

/// <summary>A historical value of a sensor.</summary>
public sealed record HistoryPoint(
    DateTimeOffset Timestamp,
    string? RawValue,
    double? NumericValue,
    SensorStatus Status);
