namespace CourseWaitlist.Api;

/// <summary>
/// Handles HTTP requests for the course waitlist feature.
/// </summary>
public static class CourseEnrollmentHandlers
{
    /// <summary>
    /// Returns API metadata and the available course enrollment routes.
    /// </summary>
    /// <returns>An HTTP 200 result containing service information.</returns>
    public static IResult GetApiInfo() => Results.Ok(new
    {
        service = "Course Waitlist API",
        courseId = "COURSE-101",
        endpoints = new[]
        {
            "POST /api/v1/enrollments",
            "DELETE /api/v1/enrollments/{learnerId}",
            "PATCH /api/v1/waitlist/{learnerId}/prerequisite",
            "GET /api/v1/course",
            "GET /health/live",
            "GET /health/ready"
        }
    });

    /// <summary>
    /// Validates and processes a learner enrollment request.
    /// </summary>
    /// <param name="request">The enrollment request body.</param>
    /// <param name="service">The course enrollment application service.</param>
    /// <returns>HTTP 200, 400, 409, or 422 depending on the enrollment result.</returns>
    public static IResult Enroll(
        EnrollRequest? request,
        ICourseEnrollmentService service,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        // Use structured fields and avoid logging request bodies or learner identifiers.
        var logger = loggerFactory.CreateLogger(nameof(CourseEnrollmentHandlers));
        cancellationToken.ThrowIfCancellationRequested();
        var errors = EndpointValidation.ValidateEnrollment(request);
        if (errors.Count > 0)
        {
            logger.LogWarning("Enrollment request rejected because validation failed.");
            return Results.ValidationProblem(errors);
        }

        var result = service.Enroll(request!.LearnerId, request.PrerequisiteSatisfied!.Value, cancellationToken);
        // Log the business outcome and remaining capacity without recording personal data.
        logger.LogInformation(
            "Enrollment processed with status {EnrollmentStatus}, available seats {AvailableSeats}, and waitlist position {WaitlistPosition}.",
            result.Status,
            result.AvailableSeats,
            result.WaitlistPosition);
        return result.Status switch
        {
            EnrollmentStatus.InvalidRequest => Results.BadRequest(result),
            EnrollmentStatus.PrerequisiteNotMet => Results.UnprocessableEntity(result),
            EnrollmentStatus.Duplicate => Results.Conflict(result),
            _ => Results.Ok(result)
        };
    }

    /// <summary>
    /// Validates and drops an enrolled learner.
    /// </summary>
    /// <param name="learnerId">The normalized learner identifier from the route.</param>
    /// <param name="service">The course enrollment application service.</param>
    /// <returns>HTTP 200, 400, or 404 depending on the drop result.</returns>
    public static IResult Drop(
        string learnerId,
        ICourseEnrollmentService service,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(nameof(CourseEnrollmentHandlers));
        cancellationToken.ThrowIfCancellationRequested();
        var errors = EndpointValidation.ValidateLearnerId(learnerId);
        if (errors.Count > 0)
        {
            logger.LogWarning("Drop request rejected because validation failed.");
            return Results.ValidationProblem(errors);
        }

        var result = service.Drop(learnerId, cancellationToken);
        // Record whether promotion occurred without including either learner's identifier.
        logger.LogInformation(
            "Drop processed with status {DropStatus}, available seats {AvailableSeats}, and learner promoted {LearnerPromoted}.",
            result.Status,
            result.AvailableSeats,
            result.PromotedLearnerId is not null);
        return result.Status switch
        {
            DropStatus.InvalidRequest => Results.BadRequest(result),
            DropStatus.NotEnrolled => Results.NotFound(result),
            _ => Results.Ok(result)
        };
    }

    /// <summary>
    /// Updates prerequisite eligibility for a learner currently on the waitlist.
    /// </summary>
    /// <param name="learnerId">The normalized learner identifier from the route.</param>
    /// <param name="request">The prerequisite status update body.</param>
    /// <param name="service">The course enrollment application service.</param>
    /// <returns>HTTP 200, 400, or 404 depending on the update result.</returns>
    public static IResult UpdatePrerequisite(
        string learnerId,
        PrerequisiteUpdateRequest? request,
        ICourseEnrollmentService service,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(nameof(CourseEnrollmentHandlers));
        cancellationToken.ThrowIfCancellationRequested();
        var errors = EndpointValidation.ValidatePrerequisiteUpdate(learnerId, request);
        if (errors.Count > 0)
        {
            logger.LogWarning("Waitlist eligibility update rejected because validation failed.");
            return Results.ValidationProblem(errors);
        }

        var result = service.UpdateWaitlistEligibility(
            learnerId,
            request!.PrerequisiteSatisfied!.Value,
            cancellationToken);
        logger.LogInformation(
            "Waitlist eligibility update processed with status {UpdateStatus} and learner promoted {LearnerPromoted}.",
            result.Status,
            result.PromotedLearnerId is not null);
        return result.Status switch
        {
            EligibilityUpdateStatus.InvalidRequest => Results.BadRequest(result),
            EligibilityUpdateStatus.NotOnWaitlist => Results.NotFound(result),
            _ => Results.Ok(result)
        };
    }

    /// <summary>
    /// Returns a consistent snapshot of course capacity, enrollments, and waitlist state.
    /// </summary>
    /// <param name="service">The course enrollment application service.</param>
    /// <returns>An HTTP 200 result containing the course snapshot.</returns>
    public static IResult GetCourse(
        ICourseEnrollmentService service,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Results.Ok(service.GetSnapshot(cancellationToken));
    }
}
