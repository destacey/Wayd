namespace Wayd.Common.Application.Metrics;

/// <summary>
/// The failures metric set commands and queries report when the caller may not do something, or collided with
/// someone else, beside the domain's own rules in <c>MetricErrors</c>.
/// </summary>
/// <remarks>
/// An endpoint maps these by value: <see cref="NotFound"/> to 404, <see cref="CannotManage"/> to 403,
/// <see cref="Conflict"/> to 409, and anything else to 400.
/// </remarks>
public static class MetricAccessErrors
{
    /// <summary>
    /// The record does not exist, takes no metric set, or the caller cannot read it. Reported as 404 either way, so a
    /// metric set never confirms a record the caller cannot see.
    /// </summary>
    public const string NotFound = "Record not found.";

    /// <summary>Changing a record's metric set without being allowed to.</summary>
    public const string CannotManage = "You cannot change this record's metrics.";

    /// <summary>Someone else changed the record's metric set in the moment between reading and saving.</summary>
    public const string Conflict = "Someone else changed these metrics at the same moment. Reload them and try again.";

    /// <summary>Whether a failure is <see cref="NotFound"/>.</summary>
    public static bool IsNotFound(string? error) => error == NotFound;

    /// <summary>Whether a failure means the caller may not do this.</summary>
    public static bool IsForbidden(string? error) => error == CannotManage;

    /// <summary>Whether a failure is <see cref="Conflict"/>.</summary>
    public static bool IsConflict(string? error) => error == Conflict;
}
