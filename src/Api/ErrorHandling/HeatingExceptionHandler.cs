using Heating;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.ErrorHandling;

/// <summary>An unknown zone or holiday is a 404, a change that makes no sense a 400; both as Problem Details.</summary>
internal sealed class HeatingExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        (int Status, string Title)? problem = exception switch
        {
            HeatingNotFoundException => (StatusCodes.Status404NotFound, "Not found"),
            HeatingValidationException => (StatusCodes.Status400BadRequest, "Invalid heating change"),
            _ => null,
        };
        if (problem is not { } p)
        {
            return false;
        }

        httpContext.Response.StatusCode = p.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = p.Status, Title = p.Title, Detail = exception.Message },
        });
    }
}
