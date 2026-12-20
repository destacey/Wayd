using Wayd.Common.Application.Kpis;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Metrics;

/// <summary>
/// Answers what the caller may do with one record's metric set: the record's own rule, widened by the KPI
/// administrator's permission and narrowed by a read-only token.
/// </summary>
/// <remarks>
/// The one path every metric set command and query takes, so the waiver and the token limit are applied in one place
/// and no subject type can forget them. The waiver is the KPI administrator's because a record's metrics and its KPIs
/// are changed by the same people.
/// </remarks>
public sealed class MetricSubjectResolver(IEnumerable<IMetricSubjectType> subjectTypes, ICurrentPrincipal currentPrincipal)
{
    private readonly IEnumerable<IMetricSubjectType> _subjectTypes = subjectTypes;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <summary>
    /// The record under the registered spelling of its subject type. Fails when the subject type is not registered or
    /// takes no metric set; null when the caller cannot read the record or it does not exist.
    /// </summary>
    public async Task<Result<ResolvedMetricSubject?>> Resolve(string? subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        var descriptor = KpiSubjectTypes.Resolve(subjectType);
        if (descriptor.IsFailure)
            return Result.Failure<ResolvedMetricSubject?>(descriptor.Error);

        var implementation = _subjectTypes.FirstOrDefault(t =>
            string.Equals(t.SubjectType, descriptor.Value.Key, StringComparison.OrdinalIgnoreCase));
        if (implementation is null)
            return Result.Failure<ResolvedMetricSubject?>($"{descriptor.Value.DisplayName} records have no metric set.");

        var subject = await implementation.Resolve(subjectId, cancellationToken);
        if (subject is null)
            return Result.Success<ResolvedMetricSubject?>(null);

        var canManage = !_currentPrincipal.IsReadOnly
            && (subject.CanManage || await _currentPrincipal.HasPermission(KpiSubjectAccessResolver.AdministerPermission, cancellationToken));

        return Result.Success<ResolvedMetricSubject?>(new ResolvedMetricSubject(descriptor.Value, subjectId, subject with { CanManage = canManage }));
    }
}

/// <summary>A record whose metric set the caller can read, with its registered subject type and what the caller may do.</summary>
public sealed record ResolvedMetricSubject(KpiSubjectTypeDescriptor Descriptor, Guid SubjectId, MetricSubject Subject)
{
    /// <summary>The registered spelling of the subject type, the one metric sets are stored under.</summary>
    public string SubjectType => Descriptor.Key;
}
