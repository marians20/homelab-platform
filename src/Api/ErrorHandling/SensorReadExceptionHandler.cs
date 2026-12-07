using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.ErrorHandling;

/// <summary>
/// Turns a Home Assistant failure into Problem Details. An unknown sensor id is the caller's mistake: 404. Anything
/// else is an upstream failure, so 503 when a retry may help and 502 otherwise, never 500.
/// </summary>
internal sealed class SensorReadExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<SensorReadExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not SensorReadException ex)
        {
            return false;
        }

        logger.LogWarning(ex, "Home Assistant request failed ({Failure})", ex.Failure);

        var status = ex switch
        {
            { Failure: SensorReadFailure.NotConfigured } => StatusCodes.Status404NotFound,
            { IsTransient: true } => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status502BadGateway,
        };
        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = ex,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = status == StatusCodes.Status404NotFound ? "Unknown sensor" : "Home Assistant request failed",
                Detail = ex.Message,
            },
        });
    }
}
