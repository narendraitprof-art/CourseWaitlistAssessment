namespace CourseWaitlist.Api;

/// <summary>
/// Owns the state and invariants for one course offering.
/// </summary>
public sealed class CourseOffering
{
    // A single gate keeps seat checks, queue changes, and snapshots atomic within this process.
    private readonly object _gate = new();
    private readonly IWaitlistPromotionPolicy _promotionPolicy;
    private readonly IEnrollmentIdentifierNormalizer _identifierNormalizer;

    // Case-insensitive keys make learner identity consistent across all operations.
    private readonly Dictionary<string, bool> _enrolled = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<WaitlistEntry> _waitlist = new();

    // Retains accepted IDs after a drop so learners cannot re-enroll for this offering.
    private readonly HashSet<string> _seenLearners = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a course offering with capacity and policy dependencies.</summary>
    /// <param name="courseId">The course offering identifier.</param>
    /// <param name="capacity">The maximum number of enrolled learners.</param>
    /// <param name="promotionPolicy">The waitlist promotion strategy.</param>
    /// <param name="identifierNormalizer">The learner identifier normalizer.</param>
    public CourseOffering(
        string courseId,
        int capacity,
        IWaitlistPromotionPolicy promotionPolicy,
        IEnrollmentIdentifierNormalizer identifierNormalizer)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            throw new ArgumentException("Course id is required.", nameof(courseId));
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");

        CourseId = courseId.Trim();
        Capacity = capacity;
        _promotionPolicy = promotionPolicy ?? throw new ArgumentNullException(nameof(promotionPolicy));
        _identifierNormalizer = identifierNormalizer ?? throw new ArgumentNullException(nameof(identifierNormalizer));
    }

    public string CourseId { get; }
    public int Capacity { get; }

    /// <summary>Atomically enrolls or waitlists a learner according to capacity and eligibility.</summary>
    public EnrollmentResult Enroll(string? learnerId, bool prerequisiteSatisfied)
    {
        lock (_gate)
        {
            var id = _identifierNormalizer.Normalize(learnerId);
            if (id is null)
                return new(EnrollmentStatus.InvalidRequest, "Learner id is required.", learnerId ?? "", AvailableSeatsUnsafe(), 0);

            // Check uniqueness before prerequisite status so an existing record is always reported as duplicate.
            if (_seenLearners.Contains(id))
                return new(EnrollmentStatus.Duplicate, "Learner already has an enrollment or waitlist record for this offering.", id, AvailableSeatsUnsafe(), PositionUnsafe(id));

            // Ineligible initial requests are rejected and are not recorded on the waitlist.
            if (!prerequisiteSatisfied)
                return new(EnrollmentStatus.PrerequisiteNotMet, "Required prerequisite has not been completed.", id, AvailableSeatsUnsafe(), 0);

            _seenLearners.Add(id);

            if (_enrolled.Count < Capacity)
            {
                _enrolled.Add(id, prerequisiteSatisfied);
                return new(EnrollmentStatus.Enrolled, "Enrollment confirmed.", id, AvailableSeatsUnsafe(), 0);
            }

            _waitlist.AddLast(new WaitlistEntry(id, prerequisiteSatisfied));
            return new(EnrollmentStatus.Waitlisted, "Course is full; learner added to the waitlist.", id, 0, _waitlist.Count);
        }
    }

    /// <summary>Atomically drops an enrolled learner and promotes an eligible waitlisted learner.</summary>
    public DropResult Drop(string? learnerId)
    {
        lock (_gate)
        {
            var id = _identifierNormalizer.Normalize(learnerId);
            if (id is null)
                return new(DropStatus.InvalidRequest, "Learner id is required.", learnerId ?? "", null, AvailableSeatsUnsafe());

            if (!_enrolled.Remove(id))
                return new(DropStatus.NotEnrolled, "Learner is not currently enrolled.", id, null, AvailableSeatsUnsafe());

            // Promotion happens under the same lock as the drop, so no other request can take the new seat first.
            var promoted = _promotionPolicy.Promote(_waitlist, _enrolled, Capacity);
            return new(DropStatus.Dropped,
                promoted is null ? "Enrollment dropped; no eligible waitlisted learner was available."
                                 : $"Enrollment dropped; {promoted} was promoted.",
                id, promoted, AvailableSeatsUnsafe());
        }
    }

    /// <summary>Atomically updates waitlist eligibility and promotes a learner when capacity is available.</summary>
    public EligibilityUpdateResult UpdateWaitlistEligibility(string? learnerId, bool prerequisiteSatisfied)
    {
        lock (_gate)
        {
            var id = _identifierNormalizer.Normalize(learnerId);
            if (id is null)
                return new(EligibilityUpdateStatus.InvalidRequest, "Learner id is required.", learnerId ?? "");

            var node = _waitlist.First;
            while (node is not null)
            {
                if (string.Equals(node.Value.LearnerId, id, StringComparison.OrdinalIgnoreCase))
                {
                    node.Value = node.Value with { PrerequisiteSatisfied = prerequisiteSatisfied };

                    // If the seat is already open, reuse the normal promotion policy with updated eligibility.
                    var promoted = AvailableSeatsUnsafe() > 0
                        ? _promotionPolicy.Promote(_waitlist, _enrolled, Capacity)
                        : null;

                    return new(EligibilityUpdateStatus.Updated,
                        promoted is null ? "Waitlist prerequisite status updated."
                                         : $"Prerequisite status updated; {promoted} was promoted.",
                        id, promoted);
                }

                node = node.Next;
            }

            return new(EligibilityUpdateStatus.NotOnWaitlist, "Learner is not on the waitlist.", id);
        }
    }

    /// <summary>Returns a thread-safe snapshot of the offering state.</summary>
    public CourseSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            // Copy collections while locked so callers receive a stable snapshot, not mutable internal state.
            return new CourseSnapshot(
                CourseId,
                Capacity,
                _enrolled.Count,
                AvailableSeatsUnsafe(),
                _enrolled.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
                _waitlist.Select(x => new WaitlistSnapshot(x.LearnerId, x.PrerequisiteSatisfied)).ToArray());
        }
    }

    // Call only while holding _gate; waitlist position is calculated from current FIFO order.
    private int PositionUnsafe(string learnerId)
    {
        var position = 1;
        foreach (var entry in _waitlist)
        {
            if (string.Equals(entry.LearnerId, learnerId, StringComparison.OrdinalIgnoreCase))
                return position;
            position++;
        }
        return 0;
    }

    private int AvailableSeatsUnsafe() => Capacity - _enrolled.Count;
}
