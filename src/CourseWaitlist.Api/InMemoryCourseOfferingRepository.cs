namespace CourseWaitlist.Api;

/// <summary>
/// Provides process-local storage for the single course offering aggregate.
/// </summary>
public sealed class InMemoryCourseOfferingRepository : ICourseOfferingRepository
{
    private readonly CourseOffering _offering;

    /// <summary>Creates an in-memory repository for one course offering.</summary>
    public InMemoryCourseOfferingRepository(
        string courseId,
        int capacity,
        IWaitlistPromotionPolicy promotionPolicy,
        IEnrollmentIdentifierNormalizer identifierNormalizer)
    {
        _offering = new CourseOffering(courseId, capacity, promotionPolicy, identifierNormalizer);
    }

    /// <summary>Returns the process-local course offering aggregate.</summary>
    public CourseOffering GetOffering() => _offering;
}
