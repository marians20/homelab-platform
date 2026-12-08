using System.ComponentModel.DataAnnotations;

namespace Heating;

/// <summary>How often the heating controller runs, bound to the <c>HeatingController</c> section.</summary>
public sealed class HeatingControllerOptions
{
    public const string SectionName = "HeatingController";

    /// <summary>Seconds between two runs. The first run is at startup.</summary>
    [Range(10, 600)]
    public int IntervalSeconds { get; set; } = 60;
}
