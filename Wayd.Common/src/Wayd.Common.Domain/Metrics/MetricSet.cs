using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Metrics;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// The metrics one record has chosen to show, such as a team's: which, in what order, and how each is read.
/// </summary>
/// <remarks>
/// A record with no row follows its default set, which its subject type works out each time it is read, so a change
/// to the record or to the organization's defaults reaches it. Saving a set keeps it, even one equal to the default,
/// until the record returns to the default, which removes the row. Current only: a change applies to how the
/// record's numbers are read from then on, with no history of earlier sets beyond the Activity log.
/// <para>
/// The id is derived from the subject, so each record has exactly one possible row and two first saves at once
/// collide on the key. Which metrics apply to the record is checked by the caller, which knows the record; this
/// checks only what holds for any set.
/// </para>
/// </remarks>
public sealed class MetricSet : BaseEntity<Guid>
{
    /// <summary>
    /// The most metrics a set may hold that <see cref="MetricCatalogue"/> knows. A saved metric it no longer knows,
    /// such as one from a module switched off, is kept but not counted: the caller cannot see it, so cannot make room
    /// for it.
    /// </summary>
    public const int MaxMetrics = 20;

    // Changing this gives every row a new id, orphaning it and its activity history.
    private static readonly Guid _idNamespace = new("3f0b8d52-6c1e-4a97-b2d4-8e5a71c90f36");

    private MetricSet() { }

    private MetricSet(string subjectType, Guid subjectId, IReadOnlyList<MetricChoice> metrics)
    {
        Id = IdFor(subjectType, subjectId);
        SubjectType = subjectType;
        SubjectId = subjectId;
        Metrics = metrics;
    }

    /// <summary>The registered subject type of the record, such as <c>organization.team</c>.</summary>
    public string SubjectType { get; private init; } = default!;

    /// <summary>The record's id.</summary>
    public Guid SubjectId { get; private init; }

    /// <summary>The chosen metrics, in the order the record shows them.</summary>
    /// <remarks>
    /// A code <see cref="MetricCatalogue"/> no longer knows is kept and read as absent, so a metric whose module is
    /// switched off returns where it was.
    /// </remarks>
    public IReadOnlyList<MetricChoice> Metrics { get; private set; } = [];

    /// <summary>The id of the row for a record, whether or not it exists.</summary>
    /// <remarks>The subject type must be the registered spelling, or the id differs by casing.</remarks>
    public static Guid IdFor(string subjectType, Guid subjectId) =>
        NameBasedUuid.Create(_idNamespace, $"{subjectType}:{subjectId}");

    /// <summary>
    /// Saves a set for a record that has followed <paramref name="inherited"/>, its default set, until now.
    /// </summary>
    public static Result<MetricSet> Create(
        KpiSubjectTypeDescriptor subjectType,
        Guid subjectId,
        IReadOnlyList<MetricChoice> inherited,
        IReadOnlyList<MetricChoice> metrics,
        EventActor actor,
        Instant timestamp)
    {
        Guard.Against.Null(subjectType, nameof(subjectType));
        Guard.Against.Null(inherited, nameof(inherited));
        Guard.Against.Null(actor, nameof(actor));
        Guard.Against.Default(subjectId, nameof(subjectId));

        var invalid = Validate(metrics);
        if (invalid.IsFailure)
            return Result.Failure<MetricSet>(invalid.Error);

        var set = new MetricSet(subjectType.Key, subjectId, [.. metrics]);
        set.AddDomainEvent(new MetricSetCreatedEvent(
            set.Id, set.SubjectType, subjectType.ActivityAggregateType, subjectId, [.. inherited], set.Metrics, actor, timestamp));

        return set;
    }

    /// <summary>Replaces the chosen metrics. Returns whether anything changed.</summary>
    public Result<bool> ChangeMetrics(
        KpiSubjectTypeDescriptor subjectType, IReadOnlyList<MetricChoice> metrics, EventActor actor, Instant timestamp)
    {
        CheckSubjectType(subjectType);
        Guard.Against.Null(actor, nameof(actor));

        var invalid = Validate(metrics);
        if (invalid.IsFailure)
            return Result.Failure<bool>(invalid.Error);

        var before = Metrics;
        Metrics = [.. metrics];
        if (Metrics.SequenceEqual(before))
            return false;

        AddDomainEvent(new MetricSetMetricsChangedEvent(
            Id, SubjectType, subjectType.ActivityAggregateType, SubjectId, before, Metrics, actor, timestamp));
        return true;
    }

    /// <summary>
    /// Records that the record returns to <paramref name="inherited"/>, its default set. The caller then removes the
    /// row, so the record follows its default as it changes.
    /// </summary>
    public void Reset(KpiSubjectTypeDescriptor subjectType, IReadOnlyList<MetricChoice> inherited, EventActor actor, Instant timestamp)
    {
        CheckSubjectType(subjectType);
        Guard.Against.Null(inherited, nameof(inherited));
        Guard.Against.Null(actor, nameof(actor));

        AddDomainEvent(new MetricSetResetEvent(
            Id, SubjectType, subjectType.ActivityAggregateType, SubjectId, Metrics, [.. inherited], actor, timestamp));
    }

    /// <summary>Fails when the set is empty, too long, or names a metric twice.</summary>
    private static Result Validate(IReadOnlyList<MetricChoice> metrics)
    {
        Guard.Against.Null(metrics, nameof(metrics));

        if (metrics.Count == 0)
            return Result.Failure(MetricErrors.SetEmpty);
        if (metrics.Any(m => m is null || string.IsNullOrWhiteSpace(m.Code)))
            return Result.Failure(MetricErrors.MetricRequired);
        if (metrics.Count(m => MetricCatalogue.Resolve(m.Code).IsSuccess) > MaxMetrics)
            return Result.Failure(MetricErrors.SetTooLong);
        if (metrics.GroupBy(m => m.Code, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            return Result.Failure(MetricErrors.MetricRepeated);

        return Result.Success();
    }

    private void CheckSubjectType(KpiSubjectTypeDescriptor subjectType)
    {
        Guard.Against.Null(subjectType, nameof(subjectType));

        if (!string.Equals(subjectType.Key, SubjectType, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"This set belongs to '{SubjectType}', not '{subjectType.Key}'.", nameof(subjectType));
    }
}
