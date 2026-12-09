using System.Diagnostics.CodeAnalysis;
using ErrorReporting;
using HomeAssistantBridge.Abstractions;

namespace HomeAssistantBridge.Errors;

/// <summary>Throws the <see cref="SensorReadException"/> for each <see cref="Error"/>, with its <see cref="SensorReadFailure"/>.</summary>
/// <remarks>
/// A method that returns <c>T</c> never returns; it can stand where an expression is needed, e.g. after <c>??</c>.
/// The methods that end in <c>Failure</c> return the exception instead, for a failure handed to commands that are
/// waiting on the WebSocket connection rather than thrown.
/// </remarks>
internal static class Throw
{
    [DoesNotReturn]
    public static T ApiNotFound<T>() => throw Fail(SensorReadFailure.NotFound, Error.ApiNotFound);

    [DoesNotReturn]
    public static void ApiStatusWithoutMessage() => throw Fail(SensorReadFailure.InvalidResponse, Error.ApiStatusWithoutMessage);

    [DoesNotReturn]
    public static T StatesEndpointMissing<T>() => throw Fail(SensorReadFailure.InvalidResponse, Error.StatesEndpointMissing);

    [DoesNotReturn]
    public static T HistoryEndpointMissing<T>() => throw Fail(SensorReadFailure.InvalidResponse, Error.HistoryEndpointMissing);

    [DoesNotReturn]
    public static T ServiceNotFound<T>(string domain, string service) => throw Fail(SensorReadFailure.NotFound, Error.ServiceNotFound, domain, service);

    [DoesNotReturn]
    public static T RequestTimedOut<T>(string request, Exception inner) => throw Fail(SensorReadFailure.Transient, Error.RequestTimedOut, inner, request);

    [DoesNotReturn]
    public static T RequestTimedOutAfterRetries<T>(string request, Exception inner) =>
        throw Fail(SensorReadFailure.Transient, Error.RequestTimedOutAfterRetries, inner, request);

    [DoesNotReturn]
    public static T CircuitOpen<T>(string request, Exception inner) => throw Fail(SensorReadFailure.Transient, Error.CircuitOpen, inner, request);

    [DoesNotReturn]
    public static T RequestFailed<T>(string request, Exception inner) =>
        throw Fail(SensorReadFailure.Transient, Error.RequestFailed, inner, request, inner.Message);

    [DoesNotReturn]
    public static T TokenRejected<T>(int status) => throw Fail(SensorReadFailure.Unauthorized, Error.TokenRejected, status);

    [DoesNotReturn]
    public static T ServerError<T>(int status, string request) => throw Fail(SensorReadFailure.Transient, Error.ServerError, status, request);

    [DoesNotReturn]
    public static T UnexpectedStatus<T>(int status, string request) => throw Fail(SensorReadFailure.InvalidResponse, Error.UnexpectedStatus, status, request);

    [DoesNotReturn]
    public static T EmptyBody<T>(string request) => throw Fail(SensorReadFailure.InvalidResponse, Error.EmptyBody, request);

    [DoesNotReturn]
    public static T MalformedJson<T>(string request, Exception inner) => throw Fail(SensorReadFailure.InvalidResponse, Error.MalformedJson, inner, request);

    [DoesNotReturn]
    public static T HistoryEntryWithoutTimestamp<T>() => throw Fail(SensorReadFailure.InvalidResponse, Error.HistoryEntryWithoutTimestamp);

    [DoesNotReturn]
    public static void SensorNotMapped(SensorId sensorId) =>
        throw new SensorReadException(SensorReadFailure.NotConfigured, Error.SensorNotMapped.Code, Error.SensorNotMapped.Format(sensorId), sensorId);

    [DoesNotReturn]
    public static T EntityNotFound<T>(SensorId sensorId, string entityId) =>
        throw new SensorReadException(SensorReadFailure.NotFound, Error.EntityNotFound.Code, Error.EntityNotFound.Format(sensorId, entityId), sensorId);

    /// <summary>Throws <paramref name="failure"/> again, for <paramref name="sensorId"/>: same code and kind, the message prefixed with the sensor.</summary>
    /// <typeparam name="T">What the caller would have returned.</typeparam>
    [DoesNotReturn]
    public static T ForSensor<T>(SensorReadException failure, SensorId sensorId) =>
        throw new SensorReadException(failure.Failure, failure.Code, $"Sensor '{sensorId}': {failure.Message}", sensorId, failure);

    [DoesNotReturn]
    public static T SwitchNotFound<T>(string entityId) => throw Fail(SensorReadFailure.NotFound, Error.SwitchNotFound, entityId);

    [DoesNotReturn]
    public static T EmptyCommandResult<T>(string command) => throw Fail(SensorReadFailure.InvalidResponse, Error.EmptyCommandResult, command);

    [DoesNotReturn]
    public static T CommandTimedOut<T>(string command, int seconds, Exception inner) =>
        throw Fail(SensorReadFailure.Transient, Error.CommandTimedOut, inner, command, seconds);

    [DoesNotReturn]
    public static T WebSocketFailed<T>(Exception inner) => throw Fail(SensorReadFailure.Transient, Error.WebSocketFailed, inner, inner.Message);

    [DoesNotReturn]
    public static T ClosedDuringAuthentication<T>() => throw Fail(SensorReadFailure.Transient, Error.ClosedDuringAuthentication);

    [DoesNotReturn]
    public static void UnexpectedHandshake(string? actual, string expected) =>
        throw Fail(SensorReadFailure.InvalidResponse, Error.UnexpectedHandshake, actual, expected);

    [DoesNotReturn]
    public static void ConnectionClosedRetry() => throw Fail(SensorReadFailure.Transient, Error.ConnectionClosedRetry);

    [DoesNotReturn]
    public static T WebSocketTokenRejected<T>(string reason) => throw Fail(SensorReadFailure.Unauthorized, Error.WebSocketTokenRejected, reason);

    /// <summary>Home Assistant refused a WebSocket command; <paramref name="failure"/> is the kind its error code maps to.</summary>
    public static SensorReadException CommandRefusedFailure(SensorReadFailure failure, string command, string haCode, string haMessage) =>
        failure == SensorReadFailure.Unauthorized
            ? Fail(failure, Error.CommandRefusedUnauthorized, command, haCode, haMessage)
            : Fail(failure, Error.CommandRefused, command, haCode, haMessage);

    public static SensorReadException ConnectionClosedFailure() => Fail(SensorReadFailure.Transient, Error.ConnectionClosed);

    public static SensorReadException ClientStoppedFailure() => Fail(SensorReadFailure.Transient, Error.ClientStopped);

    public static SensorReadException ConnectionLostFailure(Exception inner) => Fail(SensorReadFailure.Transient, Error.ConnectionLost, inner, inner.Message);

    private static SensorReadException Fail(SensorReadFailure failure, ErrorDefinition error, params object?[] values) =>
        new(failure, error.Code, error.Format(values));

    private static SensorReadException Fail(SensorReadFailure failure, ErrorDefinition error, Exception inner, params object?[] values) =>
        new(failure, error.Code, error.Format(values), innerException: inner);
}
