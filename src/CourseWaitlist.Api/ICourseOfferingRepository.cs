namespace CourseWaitlist.Api;

/// <summary>
/// Defines retrieval of the course offering aggregate.
/// </summary>
public interface ICourseOfferingRepository
{
    /// <summary>Returns the course offering aggregate.</summary>
    CourseOffering GetOffering();
}
