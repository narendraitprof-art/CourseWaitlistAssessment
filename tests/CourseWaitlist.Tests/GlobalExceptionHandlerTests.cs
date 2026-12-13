using System.Text.Json;
using CourseWaitlist.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CourseWaitlist.Tests;

/// <summary>
/// Verifies safe HTTP responses for unexpected request failures.
/// </summary>
public sealed class GlobalExceptionHandlerTests
{
    /// <summary>
    /// Ensures unexpected exceptions produce a generic 500 problem response with a trace identifier.
    /// </summary>
    [Fact]
    public async Task TryHandleAsync_WhenResponseHasNotStarted_WritesSafeProblemDetails()
    {
        // Arrange: provide response services, a response stream, and a trace ID for the problem document.
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var serviceProvider = services;
        var context = new DefaultHttpContext { RequestServices = serviceProvider };
        await using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;
        context.TraceIdentifier = "trace-test-123";
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        // Act: handle an unexpected exception as the application-wide middleware would.
        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("sensitive internal details"),
            CancellationToken.None);

        // Assert: expose a generic problem response and trace ID, not exception details.
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        responseBody.Position = 0;
        using var document = await JsonDocument.ParseAsync(responseBody);
        var problem = document.RootElement;
        Assert.Equal("An unexpected error occurred.", problem.GetProperty("title").GetString());
        Assert.Equal(StatusCodes.Status500InternalServerError, problem.GetProperty("status").GetInt32());
        Assert.Equal("trace-test-123", problem.GetProperty("traceId").GetString());
        Assert.DoesNotContain("sensitive internal details", problem.ToString());
    }

    /// <summary>
    /// Ensures the exception handler does not write a response after request cancellation.
    /// </summary>
    [Fact]
    public async Task TryHandleAsync_WhenCancelled_ReturnsFalse()
    {
        // Arrange: cancel exception handling before it can write to the response.
        var context = new DefaultHttpContext();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        // Act: ask the handler to process an exception with a cancelled token.
        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("request cancelled"),
            cancellationSource.Token);

        // Assert: the cancelled request is left for the server to terminate.
        Assert.False(handled);
        Assert.Equal(0, context.Response.Body.Length);
    }
}
