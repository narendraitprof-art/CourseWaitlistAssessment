using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CourseWaitlist.Api;

/// <summary>
/// Logs unhandled request exceptions and returns a safe RFC 7807 response.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>
    /// Converts an unhandled request exception into a generic problem response without exposing internals.
    /// </summary>
    /// <param name="httpContext">The current HTTP request and response context.</param>
    /// <param name="exception">The unhandled exception to log.</param>
    /// <param name="cancellationToken">The token for cancellation of exception handling.</param>
    /// <returns>True when the exception response was written; otherwise false.</returns>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted || cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        logger.LogError(
            exception,
            "Unhandled exception while processing {RequestMethod} for endpoint {EndpointName}.",
            httpContext.Request.Method,
            httpContext.GetEndpoint()?.DisplayName ?? "unmatched endpoint");

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "The request could not be completed. Use the trace ID when contacting support."
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await Results.Problem(problem).ExecuteAsync(httpContext);
        return true;
    }
}
