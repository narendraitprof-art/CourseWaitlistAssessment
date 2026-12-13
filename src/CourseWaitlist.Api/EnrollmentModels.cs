namespace CourseWaitlist.Api;

public enum EnrollmentStatus
{
    Enrolled,
    Waitlisted,
    InvalidRequest,
    PrerequisiteNotMet,
    Duplicate
}

public sealed record EnrollmentResult(
    EnrollmentStatus Status,
    string Message,
    string LearnerId,
    int AvailableSeats,
    int WaitlistPosition);

public enum DropStatus { Dropped, InvalidRequest, NotEnrolled }

public sealed record DropResult(
    DropStatus Status,
    string Message,
    string LearnerId,
    string? PromotedLearnerId,
    int AvailableSeats);

public enum EligibilityUpdateStatus { Updated, NotOnWaitlist, InvalidRequest }

public sealed record EligibilityUpdateResult(
    EligibilityUpdateStatus Status,
    string Message,
    string LearnerId,
    string? PromotedLearnerId = null);

public sealed record CourseSnapshot(
    string CourseId,
    int Capacity,
    int EnrolledCount,
    int AvailableSeats,
    IReadOnlyList<string> EnrolledLearners,
    IReadOnlyList<WaitlistSnapshot> Waitlist);

public sealed record WaitlistSnapshot(string LearnerId, bool PrerequisiteSatisfied);

public sealed record EnrollRequest(string? LearnerId, bool? PrerequisiteSatisfied);
public sealed record PrerequisiteUpdateRequest(bool? PrerequisiteSatisfied);
