namespace CourseWaitlist.Api;

/// <summary>
/// Defines enrollment operations exposed by the application service.
/// </summary>
public interface ICourseEnrollmentService
{
    /// <summary>Enrolls or waitlists a learner unless the request has been cancelled.</summary>
    EnrollmentResult Enroll(string? learnerId, bool prerequisiteSatisfied, CancellationToken cancellationToken = default);

    /// <summary>Drops an enrolled learner unless the request has been cancelled.</summary>
    DropResult Drop(string? learnerId, CancellationToken cancellationToken = default);

    /// <summary>Updates waitlist prerequisite eligibility unless the request has been cancelled.</summary>
    EligibilityUpdateResult UpdateWaitlistEligibility(
        string? learnerId,
        bool prerequisiteSatisfied,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a snapshot of course state unless the request has been cancelled.</summary>
    CourseSnapshot GetSnapshot(CancellationToken cancellationToken = default);
}
