using System.ComponentModel.DataAnnotations;

namespace Api.Models;

/// <summary>Turns the heating on or off.</summary>
/// <param name="Enabled"><c>true</c> to run the schedule, <c>false</c> to only guard the frost floor.</param>
public sealed record SetHeatingEnabledRequest([Required] bool? Enabled);
