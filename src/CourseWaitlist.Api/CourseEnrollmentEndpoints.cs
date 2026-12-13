using Microsoft.AspNetCore.RateLimiting;

namespace CourseWaitlist.Api;

/// <summary>
/// Registers the course waitlist Minimal API routes.
/// </summary>
public static class CourseEnrollmentEndpoints
{
    /// <summary>
    /// Maps API discovery, enrollment, drop, prerequisite, and course snapshot endpoints.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The endpoint route builder for fluent registration.</returns>
    public static IEndpointRouteBuilder MapCourseEnrollmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1")
            .WithTags("Course Waitlist", "v1")
            .RequireRateLimiting("course-waitlist-api");

        // GET /api/v1: discovers the service and links the available course routes.
        api.MapGet("/", CourseEnrollmentHandlers.GetApiInfo)
            .WithName("GetApiInfo")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        // POST /api/v1/enrollments: enrolls an eligible learner or adds one to the waitlist.
        api.MapPost("/enrollments", CourseEnrollmentHandlers.Enroll)
            .WithName("EnrollLearner")
            .Accepts<EnrollRequest>("application/json")
            .Produces<EnrollmentResult>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        // DELETE /api/v1/enrollments/{learnerId}: drops an enrolled learner and promotes when possible.
        api.MapDelete("/enrollments/{learnerId}", CourseEnrollmentHandlers.Drop)
            .WithName("DropLearner")
            .Produces<DropResult>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        // PATCH /api/v1/waitlist/{learnerId}/prerequisite: updates eligibility and rechecks promotion.
        api.MapPatch("/waitlist/{learnerId}/prerequisite", CourseEnrollmentHandlers.UpdatePrerequisite)
            .WithName("UpdateWaitlistPrerequisite")
            .Accepts<PrerequisiteUpdateRequest>("application/json")
            .Produces<EligibilityUpdateResult>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        // GET /api/v1/course: returns a consistent snapshot of capacity and learner state.
        api.MapGet("/course", CourseEnrollmentHandlers.GetCourse)
            .WithName("GetCourseSnapshot")
            .Produces<CourseSnapshot>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}
