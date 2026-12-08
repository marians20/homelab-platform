using System.ComponentModel.DataAnnotations;

namespace Heating;

/// <summary>The heating's settings: the global switch, the boiler, and how the controller behaves.</summary>
/// <param name="Enabled">Whether the schedule runs. Off, every zone is only kept above <paramref name="FrostFloor"/>.</param>
/// <param name="BoilerActuatorId">The logical id of the boiler's actuator; <c>null</c> for the one whose kind is Boiler.</param>
/// <param name="TimeZone">The IANA time zone the programs' times are in, e.g. <c>Europe/Bucharest</c>.</param>
/// <param name="FrostFloor">The temperature, in °C, every zone is kept above while heating is off.</param>
/// <param name="TurnOnBelow">How far, in °C, below its target a leading zone starts the boiler.</param>
/// <param name="TurnOffAbove">How far, in °C, above its target a leading zone stops asking for heat.</param>
/// <param name="MinimumOnMinutes">How long the boiler stays on once started.</param>
/// <param name="MinimumOffMinutes">How long the boiler stays off once stopped.</param>
/// <param name="GuardMargin">How far, in °C, above its minimum a cold zone stops asking for heat.</param>
/// <param name="LeadCeiling">How far, in °C, above its target a leading zone may get while a cold zone is heated.</param>
/// <param name="MaximumRunMinutes">The longest the boiler may run without a break.</param>
/// <param name="StaleAfterMinutes">How old a sensor reading may be before it is ignored.</param>
public sealed record HeatingSettingsInfo(
    bool Enabled,
    [StringLength(255)] string? BoilerActuatorId,
    [Required, StringLength(64)] string TimeZone,
    [Range(0, 15)] decimal FrostFloor,
    [Range(0.1, 2)] decimal TurnOnBelow,
    [Range(0, 2)] decimal TurnOffAbove,
    [Range(1, 60)] int MinimumOnMinutes,
    [Range(1, 60)] int MinimumOffMinutes,
    [Range(0.1, 3)] decimal GuardMargin,
    [Range(0.5, 5)] decimal LeadCeiling,
    [Range(30, 720)] int MaximumRunMinutes,
    [Range(5, 1440)] int StaleAfterMinutes);
