using System.ComponentModel.DataAnnotations;
using Persistence.Entities;

namespace Heating;

/// <summary>A period that replaces the weekly program, such as being away.</summary>
/// <param name="Name">The name, e.g. <c>Ski trip</c>.</param>
/// <param name="Start">When it starts (inclusive).</param>
/// <param name="End">When it ends (exclusive). After <paramref name="Start"/>.</param>
/// <param name="Level">The level the zones are held at.</param>
/// <param name="Priority">Which of two overlapping periods wins: the higher one.</param>
/// <param name="ZoneId">The zone it applies to; <c>null</c> for every zone.</param>
public sealed record HolidayDefinition(
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    DateTimeOffset Start,
    DateTimeOffset End,
    HeatingLevel Level,
    int Priority = 0,
    int? ZoneId = null);
