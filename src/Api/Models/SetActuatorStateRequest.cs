using System.ComponentModel.DataAnnotations;

namespace Api.Models;

/// <summary>Turns an actuator on or off.</summary>
/// <param name="On"><c>true</c> to turn it on, <c>false</c> to turn it off.</param>
public sealed record SetActuatorStateRequest([Required] bool? On);
