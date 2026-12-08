namespace Persistence.Entities;

/// <summary>The heating's single settings row: the global switch, the boiler, and how the controller behaves.</summary>
public sealed class HeatingSettings
{
    /// <summary>The id of the only row.</summary>
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    /// <summary>Gets or sets a value indicating whether the schedule runs. Off, every zone is only kept above <see cref="FrostFloor"/>.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets the logical id of the boiler's actuator; <c>null</c> for the one whose kind is Boiler.</summary>
    public string? BoilerActuatorId { get; set; }

    /// <summary>Gets or sets the IANA time zone the programs' times are in, e.g. <c>Europe/Bucharest</c>.</summary>
    public required string TimeZone { get; set; }

    /// <summary>Gets or sets the temperature, in °C, every zone is kept above while heating is off.</summary>
    public decimal FrostFloor { get; set; }

    /// <summary>Gets or sets how far, in °C, below its target a leading zone starts the boiler.</summary>
    public decimal TurnOnBelow { get; set; }

    /// <summary>Gets or sets how far, in °C, above its target a leading zone stops asking for heat.</summary>
    public decimal TurnOffAbove { get; set; }

    /// <summary>Gets or sets how long, in minutes, the boiler stays on once started.</summary>
    public int MinimumOnMinutes { get; set; }

    /// <summary>Gets or sets how long, in minutes, the boiler stays off once stopped.</summary>
    public int MinimumOffMinutes { get; set; }

    /// <summary>Gets or sets how far, in °C, above its minimum a cold zone stops asking for heat.</summary>
    public decimal GuardMargin { get; set; }

    /// <summary>Gets or sets how far, in °C, above its target a leading zone may get while a cold zone is heated.</summary>
    public decimal LeadCeiling { get; set; }

    /// <summary>Gets or sets the longest the boiler may run without a break, in minutes.</summary>
    public int MaximumRunMinutes { get; set; }

    /// <summary>Gets or sets how old, in minutes, a sensor reading may be before it is ignored.</summary>
    public int StaleAfterMinutes { get; set; }
}
