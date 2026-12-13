using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// When a metric applies to a team of one methodology, and where it sits in that methodology's default set.
/// </summary>
/// <param name="Methodology">The methodology the rule is for.</param>
/// <param name="RequiresCadence">
/// Whether the metric applies only to a team that has a reporting cadence, such as velocity on a Kanban team, whose
/// periods are its cadence's.
/// </param>
/// <param name="DefaultPosition">
/// The metric's position, from 1, in the default set of a team of this methodology; null when it applies but is not
/// in the default set.
/// </param>
public sealed record TeamMetricRule(Methodology Methodology, bool RequiresCadence = false, int? DefaultPosition = null)
{
    /// <summary>
    /// The subject type key Organization registers teams under, the only subject type team rules apply to. Declared
    /// here because a metric's module may not reference Organization; a test checks the two agree.
    /// </summary>
    public const string SubjectType = "organization.team";

    /// <summary>Whether the rule lets the metric apply to a team of its methodology with or without a cadence.</summary>
    public bool Allows(bool hasCadence) => !RequiresCadence || hasCadence;
}
