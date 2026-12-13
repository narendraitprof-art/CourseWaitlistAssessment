namespace CourseWaitlist.Api;

/// <summary>
/// Defines normalization rules for learner identifiers.
/// </summary>
public interface IEnrollmentIdentifierNormalizer
{
    /// <summary>Normalizes a learner identifier or returns null when it is invalid.</summary>
    string? Normalize(string? learnerId);
}

/// <summary>
/// Trims whitespace and rejects missing learner identifiers.
/// </summary>
public sealed class TrimmedEnrollmentIdentifierNormalizer : IEnrollmentIdentifierNormalizer
{
    /// <summary>Returns a trimmed identifier or null for an empty identifier.</summary>
    public string? Normalize(string? learnerId) =>
        string.IsNullOrWhiteSpace(learnerId) ? null : learnerId.Trim();
}
