using ErrorReporting;

namespace HomeAssistantBridge.Abstractions;

public enum SensorReadFailure
{
    /// <summary>The logical sensor id is not mapped to any source entity.</summary>
    NotConfigured,

    /// <summary>The source does not know the mapped entity.</summary>
    NotFound,

    /// <summary>The source rejected the credentials. Not retryable without a config change.</summary>
    Unauthorized,

    /// <summary>Network error, timeout or server error. Usually worth retrying later.</summary>
    Transient,

    /// <summary>The source answered with something that could not be understood.</summary>
    InvalidResponse,
}

/// <summary>The single exception type the sensor port surfaces to callers.</summary>
/// <remarks><see cref="CodedException.Code"/> says which error it is; <see cref="Failure"/> says what kind, e.g. whether to retry.</remarks>
public sealed class SensorReadException : CodedException
{
    public SensorReadException(
        SensorReadFailure failure,
        string code,
        string message,
        SensorId? sensorId = null,
        Exception? innerException = null)
        : base(code, message, innerException)
    {
        Failure = failure;
        SensorId = sensorId;
    }

    public SensorReadFailure Failure { get; }

    public SensorId? SensorId { get; }

    public bool IsTransient => Failure == SensorReadFailure.Transient;
}
