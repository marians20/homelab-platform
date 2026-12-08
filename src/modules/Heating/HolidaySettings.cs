using System.ComponentModel.DataAnnotations;
using Persistence.Entities;

namespace Heating;

/// <summary>A holiday in a <see cref="SettingsFile"/>.</summary>
/// <param name="Name">The name.</param>
/// <param name="Start">When it starts (inclusive).</param>
/// <param name="End">When it ends (exclusive).</param>
/// <param name="Level">The level the zones are held at.</param>
/// <param name="Priority">Which of two overlapping periods wins: the higher one.</param>
/// <param name="Zone">The name of the zone it applies to; <c>null</c> for every zone.</param>
public sealed record HolidaySettings(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    DateTimeOffset Start,
    DateTimeOffset End,
    HeatingLevel Level,
    int Priority,
    string? Zone);
