using System.ComponentModel.DataAnnotations;

namespace Heating;

/// <summary>Heats a zone for a while, whatever its temperature.</summary>
/// <param name="Minutes">How long, in minutes.</param>
public sealed record BoostRequest([Range(5, 240)] int Minutes = 60);
