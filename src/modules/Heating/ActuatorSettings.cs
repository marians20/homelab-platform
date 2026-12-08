using System.ComponentModel.DataAnnotations;
using Persistence.Entities;

namespace Heating;

/// <summary>An actuator in a <see cref="SettingsFile"/>.</summary>
/// <param name="Id">Its logical id.</param>
/// <param name="Name">Its name, for people reading the file.</param>
/// <param name="Kind">What it drives, e.g. the boiler.</param>
public sealed record ActuatorSettings([Required] string Id, string? Name, ActuatorKind? Kind);
