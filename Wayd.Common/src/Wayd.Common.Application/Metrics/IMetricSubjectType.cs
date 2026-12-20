using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Metrics;

/// <summary>
/// How one kind of record answers, for its metric set: whether it exists, whether the caller may read and change
/// it, what its default set is, and which metrics apply to it.
/// </summary>
/// <remarks>
/// The records, their rules and what decides their default set belong to the modules, so each module implements this
/// once per subject type, in its own Application project, and Infrastructure registers it. Every metric set command
/// and query asks it first, through <see cref="MetricSubjectResolver"/>.
/// <para>
/// <strong>It decides from the record as it is now</strong>, so a change to the record, such as a team's methodology,
/// changes its default set and what applies to it the moment it is made.
/// </para>
/// <para>
/// <strong>Deliberately unmarked</strong>, like <c>IKpiSubjectType</c>: the marker scan registers a class only under
/// its first interface. Registration is explicit, and the implementation must be <c>public</c>, because Wolverine's
/// generated handlers construct it directly.
/// </para>
/// </remarks>
public interface IMetricSubjectType
{
    /// <summary>The registered subject type this answers for, spelled as its descriptor's key.</summary>
    string SubjectType { get; }

    /// <summary>
    /// The record as its metric set sees it, or null when the caller cannot read it, it does not exist, or it is a
    /// kind of record of this subject type that takes no metric set; every caller reports that as not found.
    /// </summary>
    /// <remarks>
    /// Answer by the record's own rule only. The KPI administrator's waiver and a read-only token's limit are applied
    /// once, by <see cref="MetricSubjectResolver"/>.
    /// </remarks>
    Task<MetricSubject?> Resolve(Guid subjectId, CancellationToken cancellationToken);
}

/// <summary>One record as its metric set sees it.</summary>
/// <param name="Name">The record's name, for a heading.</param>
/// <param name="Code">The record's short code or key, for display, when it has one.</param>
/// <param name="CanManage">Whether the caller may change its metric set.</param>
/// <param name="DefaultSet">The metrics it shows until it saves a set of its own, in order.</param>
/// <param name="Applicable">
/// Every metric that applies to it, from <see cref="MetricCatalogue"/>: what it may add to its set. A metric in a
/// saved set that is not here no longer applies, and is marked so rather than removed.
/// </param>
public sealed record MetricSubject(
    string Name,
    string? Code,
    bool CanManage,
    IReadOnlyList<MetricDescriptor> DefaultSet,
    IReadOnlyCollection<MetricDescriptor> Applicable)
{
    /// <summary>The default set as a saved set would hold it, every metric shown on the home page and read with its defaults.</summary>
    public IReadOnlyList<MetricChoice> DefaultChoices => [.. DefaultSet.Select(MetricChoice.Default)];

    /// <summary>Whether <paramref name="metric"/> applies to the record.</summary>
    public bool Applies(MetricDescriptor metric) =>
        Applicable.Any(m => string.Equals(m.Code, metric.Code, StringComparison.OrdinalIgnoreCase));
}
