namespace Persistence.Entities;

/// <summary>What the heating controller last decided about the boiler. One row.</summary>
public sealed class HeatingStatus
{
    /// <summary>The id of the only row.</summary>
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    /// <summary>Gets or sets a value indicating whether the controller wants the boiler on.</summary>
    public bool BoilerOn { get; set; }

    /// <summary>Gets or sets when the controller last turned the boiler on or off.</summary>
    public DateTimeOffset? LastSwitchedAt { get; set; }

    /// <summary>Gets or sets why, in words, e.g. <c>On: Office 15.8 °C is below its minimum 16.0 °C</c>.</summary>
    public required string Reason { get; set; }

    /// <summary>Gets or sets when the controller last ran.</summary>
    public DateTimeOffset? EvaluatedAt { get; set; }
}
