namespace CourseWaitlist.Api;

/// <summary>
/// Provides the application-level enrollment API and delegates state transitions to the course offering.
/// </summary>
public sealed class CourseEnrollmentService : ICourseEnrollmentService
{
    private readonly CourseOffering _offering;

    /// <summary>Creates a service backed by the default in-memory implementation.</summary>
    /// <param name="courseId">The course offering identifier.</param>
    /// <param name="capacity">The maximum number of enrolled learners.</param>
    public CourseEnrollmentService(string courseId, int capacity)
        : this(new InMemoryCourseOfferingRepository(
            courseId,
            capacity,
            new EarliestEligibleWaitlistPromotionPolicy(),
            new TrimmedEnrollmentIdentifierNormalizer()))
    {
    }

    /// <summary>Creates a service backed by the supplied offering repository.</summary>
    /// <param name="repository">The repository used to obtain the course offering.</param>
    public CourseEnrollmentService(ICourseOfferingRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _offering = repository.GetOffering();
    }

    /// <summary>Enrolls or waitlists a learner for the offering.</summary>
    public EnrollmentResult Enroll(
        string? learnerId,
        bool prerequisiteSatisfied,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _offering.Enroll(learnerId, prerequisiteSatisfied);
    }

    /// <summary>Drops an enrolled learner and applies waitlist promotion.</summary>
    public DropResult Drop(string? learnerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _offering.Drop(learnerId);
    }

    /// <summary>Updates a waiting learner's prerequisite status and rechecks promotion.</summary>
    public EligibilityUpdateResult UpdateWaitlistEligibility(
        string? learnerId,
        bool prerequisiteSatisfied,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _offering.UpdateWaitlistEligibility(learnerId, prerequisiteSatisfied);
    }

    /// <summary>Returns a consistent snapshot of the course offering.</summary>
    public CourseSnapshot GetSnapshot(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _offering.GetSnapshot();
    }
}
