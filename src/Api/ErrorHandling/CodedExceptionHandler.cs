using ErrorReporting;
using HomeAssistantBridge.Abstractions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.ErrorHandling;

/// <summary>
/// Answers every <see cref="CodedException"/> with Problem Details carrying the error's <c>code</c>.
/// </summary>
/// <remarks>
/// Not found is a 404, a refused change a 400 and a refused sign-in a 401. A Home Assistant failure is an upstream failure: 503 when a retry
/// may help and 502 otherwise, except an unknown sensor id, which is the caller's mistake (404). Anything else is a 500.
/// </remarks>
internal sealed class CodedExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<CodedExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not CodedException coded)
        {
            return false;
        }

        if (coded is SensorReadException failure)
        {
            logger.HomeAssistantRequestFailed(failure, failure.Failure);
        }

        var (status, title) = coded switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            ValidationException => (StatusCodes.Status400BadRequest, "Invalid request"),
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Not signed in"),
            SensorReadException { Failure: SensorReadFailure.NotConfigured } => (StatusCodes.Status404NotFound, "Unknown sensor"),
            SensorReadException { IsTransient: true } => (StatusCodes.Status503ServiceUnavailable, "Home Assistant request failed"),
            SensorReadException => (StatusCodes.Status502BadGateway, "Home Assistant request failed"),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error"),
        };

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = coded,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = coded.Message,
                Extensions = { ["code"] = coded.Code },
            },
        });
    }
}
