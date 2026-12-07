using System.Text.Json.Serialization;

namespace Messaging.Sensors;

/// <summary>Whether a sensor's value could be read. Sent as a string (<c>"Ok"</c>), so new values never shift old ones.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SensorState>))]
public enum SensorState
{
    /// <summary>The sensor reports a value.</summary>
    Ok,

    /// <summary>The sensor is offline or its integration is down.</summary>
    Unavailable,

    /// <summary>The sensor is online but has no value yet.</summary>
    Unknown,
}
