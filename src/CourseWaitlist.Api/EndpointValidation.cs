namespace CourseWaitlist.Api;

/// <summary>
/// Provides validation for course waitlist HTTP endpoint inputs.
/// </summary>
public static class EndpointValidation
{
    /// <summary>The maximum number of characters accepted for a learner identifier.</summary>
    public const int MaximumLearnerIdLength = 128;

    /// <summary>Validates a learner identifier supplied by a route or request body.</summary>
    /// <param name="learnerId">The learner identifier to validate.</param>
    /// <returns>A dictionary containing field names and validation messages.</returns>
    public static IDictionary<string, string[]> ValidateLearnerId(string? learnerId)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(learnerId))
        {
            errors["learnerId"] = ["Learner id is required."];
        }
        else if (learnerId.Trim().Length > MaximumLearnerIdLength)
        {
            errors["learnerId"] = [$"Learner id cannot exceed {MaximumLearnerIdLength} characters."];
        }

        return errors;
    }

    /// <summary>Validates the complete enrollment request body.</summary>
    /// <param name="request">The enrollment request to validate.</param>
    /// <returns>A dictionary containing field names and validation messages.</returns>
    public static IDictionary<string, string[]> ValidateEnrollment(EnrollRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (request is null)
        {
            errors["request"] = ["Enrollment request body is required."];
            return errors;
        }

        foreach (var error in ValidateLearnerId(request.LearnerId))
            errors[error.Key] = error.Value;

        if (request.PrerequisiteSatisfied is null)
            errors["prerequisiteSatisfied"] = ["Prerequisite satisfied is required."];

        return errors;
    }

    /// <summary>Validates a waitlist prerequisite update route and request body.</summary>
    /// <param name="learnerId">The learner identifier in the route.</param>
    /// <param name="request">The prerequisite update request to validate.</param>
    /// <returns>A dictionary containing field names and validation messages.</returns>
    public static IDictionary<string, string[]> ValidatePrerequisiteUpdate(string? learnerId, PrerequisiteUpdateRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        foreach (var error in ValidateLearnerId(learnerId))
            errors[error.Key] = error.Value;

        if (request is null)
            errors["request"] = ["Prerequisite update request body is required."];
        else if (request.PrerequisiteSatisfied is null)
            errors["prerequisiteSatisfied"] = ["Prerequisite satisfied is required."];

        return errors;
    }
}
