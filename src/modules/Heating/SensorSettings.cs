using System.ComponentModel.DataAnnotations;

namespace Heating;

/// <summary>A temperature sensor in a <see cref="SettingsFile"/>.</summary>
/// <param name="Id">Its logical id.</param>
/// <param name="Name">Its name, for people reading the file.</param>
/// <param name="Enabled">Whether the Worker polls it.</param>
public sealed record SensorSettings([Required] string Id, string? Name, bool Enabled);
