using System.ComponentModel.DataAnnotations;

namespace Heating;

/// <summary>Holds a zone at a temperature until a given time.</summary>
/// <param name="Temperature">The temperature, in °C.</param>
/// <param name="Until">When the hold ends; in the future.</param>
public sealed record HoldRequest([Range(5, 30)] decimal Temperature, DateTimeOffset Until);
