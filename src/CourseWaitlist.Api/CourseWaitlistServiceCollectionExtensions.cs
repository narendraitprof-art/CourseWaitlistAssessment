namespace CourseWaitlist.Api;

/// <summary>
/// Registers the course waitlist feature with an application dependency-injection container.
/// </summary>
public static class CourseWaitlistServiceCollectionExtensions
{
    /// <summary>
    /// Registers the offering, application service, repository, policies, and identifier normalizer.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="courseId">The course offering identifier.</param>
    /// <param name="capacity">The maximum number of enrolled learners.</param>
    /// <returns>The configured service collection.</returns>
    public static IServiceCollection AddCourseWaitlist(
        this IServiceCollection services,
        string courseId,
        int capacity)
    {
        // These stateless policies can be shared for the lifetime of the application.
        services.AddSingleton<IWaitlistPromotionPolicy, EarliestEligibleWaitlistPromotionPolicy>();
        services.AddSingleton<IEnrollmentIdentifierNormalizer, TrimmedEnrollmentIdentifierNormalizer>();
        // Keep one repository/aggregate instance so every request sees the same in-process offering state.
        services.AddSingleton<ICourseOfferingRepository>(sp =>
            new InMemoryCourseOfferingRepository(
                courseId,
                capacity,
                sp.GetRequiredService<IWaitlistPromotionPolicy>(),
                sp.GetRequiredService<IEnrollmentIdentifierNormalizer>()));
        services.AddSingleton<ICourseEnrollmentService, CourseEnrollmentService>();
        services.AddSingleton<CourseOfferingHealthCheck>();
        // Readiness runs the offering consistency check; liveness is registered separately at startup.
        services.AddHealthChecks()
            .AddCheck<CourseOfferingHealthCheck>("course-offering", tags: ["ready"]);

        return services;
    }
}
