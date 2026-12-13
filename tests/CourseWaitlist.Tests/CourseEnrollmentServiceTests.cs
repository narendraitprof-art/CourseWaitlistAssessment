using CourseWaitlist.Api;
using Xunit;

namespace CourseWaitlist.Tests;

public sealed class CourseEnrollmentServiceTests
{
    [Fact]
    public void Enroll_UsesAvailableCapacity()
    {
        // Purpose: verify eligible learners can fill all available seats.
        // Arrange: create an offering with two open seats.
        var service = new CourseEnrollmentService("TEST-COURSE", 2);

        // Act: enroll two learners who both meet the prerequisite.
        var firstResult = service.Enroll("A", true);
        var secondResult = service.Enroll("B", true);

        // Assert: both learners enroll and the course has no seats left.
        Assert.Equal(EnrollmentStatus.Enrolled, firstResult.Status);
        Assert.Equal(EnrollmentStatus.Enrolled, secondResult.Status);
        Assert.Equal(0, service.GetSnapshot().AvailableSeats);
    }

    [Fact]
    public void Enroll_WhenFull_AddsEligibleLearnerToWaitlist()
    {
        // Purpose: verify an eligible learner joins the waitlist when no seats remain.
        // Arrange: fill the only seat before requesting enrollment for another eligible learner.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);

        // Act: the second learner should be placed at the end of the waitlist.
        var result = service.Enroll("B", true);

        // Assert: the learner is waiting at position one and appears only once.
        Assert.Equal(EnrollmentStatus.Waitlisted, result.Status);
        Assert.Equal(1, result.WaitlistPosition);
        Assert.Equal(new[] { "B" }, service.GetSnapshot().Waitlist.Select(x => x.LearnerId));
    }

    [Fact]
    public void DuplicateRequest_DoesNotCreateDuplicateRecord()
    {
        // Purpose: ensure repeat requests are detected case-insensitively without changing state.
        // Arrange: fill the course and put learner B on the waitlist.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);
        service.Enroll("B", true);

        // Act: submit B again with different letter casing.
        var duplicateResult = service.Enroll("b", true);

        // Assert: case-insensitive uniqueness preserves the original state.
        Assert.Equal(EnrollmentStatus.Duplicate, duplicateResult.Status);
        var snapshot = service.GetSnapshot();
        Assert.Single(snapshot.Waitlist);
        Assert.Equal(1, snapshot.EnrolledCount);
    }

    [Fact]
    public void Drop_PromotesEarliestEligibleAndSkipsIneligibleWithoutRemovingThem()
    {
        // Purpose: verify dropping promotes the earliest eligible learner and retains skipped entries.
        // Arrange: B is first in line but becomes ineligible; C remains eligible behind B.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);
        service.Enroll("B", true);
        service.Enroll("C", true);
        service.UpdateWaitlistEligibility("B", false);

        // Act: dropping A opens a seat, so promotion scans past B to C.
        var result = service.Drop("A");

        // Assert: C is promoted and ineligible B stays queued in its original place.
        Assert.Equal(DropStatus.Dropped, result.Status);
        Assert.Equal("C", result.PromotedLearnerId);
        var snapshot = service.GetSnapshot();
        Assert.Equal(new[] { "C" }, snapshot.EnrolledLearners);
        Assert.Equal(new[] { "B" }, snapshot.Waitlist.Select(x => x.LearnerId));
        Assert.Equal(0, snapshot.AvailableSeats);
    }

    [Fact]
    public void InvalidEnrollment_DoesNotChangeState()
    {
        // Purpose: ensure an invalid learner ID is rejected without consuming capacity or altering the queue.
        // Arrange: start with an empty offering.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);

        // Act: a blank learner ID is not a valid enrollment request.
        var invalidResult = service.Enroll(" ", true);
        var snapshot = service.GetSnapshot();

        // Assert: rejection leaves the seat and waitlist untouched.
        Assert.Equal(EnrollmentStatus.InvalidRequest, invalidResult.Status);
        Assert.Equal(0, snapshot.EnrolledCount);
        Assert.Equal(1, snapshot.AvailableSeats);
        Assert.Empty(snapshot.Waitlist);
    }

    [Fact]
    public void IneligibleLearner_CannotEnrollOrJoinWaitlist()
    {
        // Purpose: ensure prerequisite failure prevents both enrollment and waitlisting.
        // Arrange: occupy capacity so an eligible request would otherwise wait.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);

        // Act: request enrollment without satisfying the prerequisite.
        var result = service.Enroll("B", false);

        // Assert: eligibility is checked before either enrollment or waitlisting.
        Assert.Equal(EnrollmentStatus.PrerequisiteNotMet, result.Status);
        Assert.Empty(service.GetSnapshot().Waitlist);
        Assert.Equal(1, service.GetSnapshot().EnrolledCount);
    }

    [Fact]
    public void InvalidAndRepeatedDrops_DoNotChangeState()
    {
        // Purpose: ensure invalid, unknown, and repeated drops return clear results without corrupting capacity.
        // Arrange: keep one known learner enrolled while testing invalid drop requests.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);

        // Act and assert: invalid, unknown, and repeated drops never remove another record.
        Assert.Equal(DropStatus.InvalidRequest, service.Drop(" ").Status);
        Assert.Equal(DropStatus.NotEnrolled, service.Drop("missing").Status);
        Assert.Equal(DropStatus.Dropped, service.Drop("A").Status);
        Assert.Equal(DropStatus.NotEnrolled, service.Drop("A").Status);
        Assert.Equal(1, service.GetSnapshot().AvailableSeats);
        Assert.Equal(0, service.GetSnapshot().EnrolledCount);
    }

    [Fact]
    public void CancelledEnrollment_DoesNotMutateCourseState()
    {
        // Purpose: ensure cancellation before processing leaves enrollment and waitlist state unchanged.
        // Arrange: cancel before the operation starts.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        // Act and assert: cancellation is surfaced before any state transition begins.
        Assert.Throws<OperationCanceledException>(() =>
            service.Enroll("A", true, cancellationSource.Token));

        var snapshot = service.GetSnapshot();
        Assert.Equal(0, snapshot.EnrolledCount);
        Assert.Equal(1, snapshot.AvailableSeats);
        Assert.Empty(snapshot.Waitlist);
    }

    [Fact]
    public async Task ConcurrentDuplicateEnrollments_CreateOnlyOneRecord()
    {
        // Purpose: verify concurrent duplicate requests still create exactly one accepted enrollment.
        // Arrange: many callers race to enroll the same learner in a one-seat offering.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        var tasks = Enumerable.Range(0, 40)
            .Select(_ => Task.Run(() => service.Enroll("same-learner", true)));

        // Act: run all requests concurrently and wait for every result.
        var results = await Task.WhenAll(tasks);

        // Assert: the service lock allows one success and marks every other request duplicate.
        Assert.Single(results, x => x.Status == EnrollmentStatus.Enrolled);
        Assert.Equal(39, results.Count(x => x.Status == EnrollmentStatus.Duplicate));
        var snapshot = service.GetSnapshot();
        Assert.Equal(1, snapshot.EnrolledCount);
        Assert.Empty(snapshot.Waitlist);
    }

    [Fact]
    public async Task CourseOfferingHealthCheck_WithValidState_IsHealthy()
    {
        // Purpose: verify the readiness check reports healthy for a valid offering state.
        // Arrange: a valid offering with one enrolled learner should remain ready.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);
        var healthCheck = new CourseOfferingHealthCheck(service);

        // Act: evaluate the readiness health check against the consistent snapshot.
        var result = await healthCheck.CheckHealthAsync(new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext());

        // Assert: a valid capacity state is reported as healthy.
        Assert.Equal(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public void EligibilityUpdate_WhenSeatIsOpen_PromotesEligibleLearner()
    {
        // Purpose: verify making a waiting learner eligible promotes them when a seat is open.
        // Arrange: fill capacity and waitlist C, initially marked ineligible.
        var service = new CourseEnrollmentService("TEST-COURSE", 2);
        service.Enroll("A", true);
        service.Enroll("B", true);
        service.Enroll("C", true);
        service.UpdateWaitlistEligibility("C", false);

        // Act: dropping A opens a seat; correcting C's eligibility should promote C.
        service.Drop("A");
        var result = service.UpdateWaitlistEligibility("C", true);

        // Assert: promotion fills the vacancy and removes C from the queue.
        Assert.Equal(EligibilityUpdateStatus.Updated, result.Status);
        Assert.Equal("C", result.PromotedLearnerId);
        Assert.Equal(new[] { "B", "C" }, service.GetSnapshot().EnrolledLearners);
        Assert.Empty(service.GetSnapshot().Waitlist);
    }

    [Fact]
    public void DroppedLearner_CannotReEnrollForSameOffering()
    {
        // Purpose: ensure dropping a learner does not clear lifetime duplicate-request protection.
        // Arrange: enroll and then drop the learner; accepted IDs remain recorded for the offering lifetime.
        var service = new CourseEnrollmentService("TEST-COURSE", 1);
        service.Enroll("A", true);
        service.Drop("A");

        // Act: the same learner tries to enroll again in this offering.
        var result = service.Enroll("A", true);

        // Assert: dropping does not clear lifetime uniqueness history.
        Assert.Equal(EnrollmentStatus.Duplicate, result.Status);
    }
    }
