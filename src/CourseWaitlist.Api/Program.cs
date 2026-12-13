using System.Globalization;
using System.Threading.RateLimiting;
using CourseWaitlist.Api;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// Keep application feature registrations in one extension so startup stays easy to scan.
builder.Services.AddCourseWaitlist(courseId: "COURSE-101", capacity: 2);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Course Waitlist API",
        Version = "v1",
        Description = "Enrollment, dropping, and waitlist promotion for one course offering."
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Partition per remote IP; health endpoints remain outside this named API policy.
    options.AddPolicy("course-waitlist-api", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CourseWaitlist.RateLimiting");
        logger.LogWarning("API request rejected by the rate limiter.");

        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.ContentType = "application/problem+json";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        await response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many requests.",
                Detail = "Please wait before retrying this API request."
            },
            cancellationToken);
    };
});

var app = builder.Build();

// Handle unhandled request exceptions consistently without exposing implementation details.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Course Waitlist API v1");
    });
}

// Routing must run first so the endpoint's named rate-limit policy is known to the limiter.
app.UseRouting();
app.UseRateLimiter();
app.MapCourseEnrollmentEndpoints();

// Liveness confirms that the process can serve requests; it does not inspect state.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).WithName("LivenessHealthCheck").WithTags("Health");

// Readiness verifies that the course offering is registered and its capacity state is consistent.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
}).WithName("ReadinessHealthCheck").WithTags("Health");

app.Run();

public partial class Program { }
