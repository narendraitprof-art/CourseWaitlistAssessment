namespace CourseWaitlist.Api;

/// <summary>
/// Promotes the earliest eligible learner while preserving the queue position of ineligible learners.
/// </summary>
public sealed class EarliestEligibleWaitlistPromotionPolicy : IWaitlistPromotionPolicy
{
    /// <summary>Promotes one eligible learner if a vacancy exists.</summary>
    public string? Promote(
        LinkedList<WaitlistEntry> waitlist,
        Dictionary<string, bool> enrolled,
        int capacity)
    {
        // Never promote when no seat is available.
        if (enrolled.Count >= capacity)
            return null;

        var node = waitlist.First;
        while (node is not null)
        {
            // Save the next node before removing the current eligible node from the linked list.
            var next = node.Next;
            if (node.Value.PrerequisiteSatisfied)
            {
                var learnerId = node.Value.LearnerId;
                waitlist.Remove(node);
                enrolled.Add(learnerId, true);
                return learnerId;
            }

            // Ineligible entries stay in place; continue scanning for the next eligible learner.
            node = next;
        }

        // The vacancy remains open when every queued learner is ineligible.
        return null;
    }
}
