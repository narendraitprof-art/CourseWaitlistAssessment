using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CourseWaitlist.Api;

/// <summary>
/// Reports whether the course offering service and its invariant state are available.
/// </summary>
public sealed class CourseOfferingHealthCheck : IHealthCheck
{
    private readonly ICourseEnrollmentService _service;

    /// <summary>
    /// Creates a health check using the course enrollment application service.
    /// </summary>
    public CourseOfferingHealthCheck(ICourseEnrollmentService service)
    {
        _service = service;
    }

    /// <summary>
    /// Checks that a consistent course snapshot satisfies capacity invariants.
    /// </summary>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var snapshot = _service.GetSnapshot();
            var invariantsHold = snapshot.Capacity > 0
                && snapshot.EnrolledCount >= 0
                && snapshot.EnrolledCount <= snapshot.Capacity
                && snapshot.AvailableSeats == snapshot.Capacity - snapshot.EnrolledCount;

            return Task.FromResult(invariantsHold
                ? HealthCheckResult.Healthy("Course offering state is consistent.")
                : HealthCheckResult.Unhealthy("Course offering capacity invariants are invalid."));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                "Course offering state could not be read.",
                exception));
        }
    }
}
