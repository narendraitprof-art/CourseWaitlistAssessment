namespace CourseWaitlist.Api;

public sealed record WaitlistEntry(string LearnerId, bool PrerequisiteSatisfied);

/// <summary>
/// Defines the policy used to promote learners from the waitlist.
/// </summary>
public interface IWaitlistPromotionPolicy
{
    /// <summary>Promotes an eligible learner when capacity is available.</summary>
    string? Promote(
        LinkedList<WaitlistEntry> waitlist,
        Dictionary<string, bool> enrolled,
        int capacity);
}
