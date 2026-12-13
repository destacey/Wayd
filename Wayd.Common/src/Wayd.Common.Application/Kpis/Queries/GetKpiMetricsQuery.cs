using Wayd.Common.Application.Kpis.Dtos;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Queries;

/// <summary>
/// The metrics Wayd can compute for a kind of record, by name: what can be chosen as a KPI's source there. A metric
/// registered but computed by no module in this deployment is left out.
/// </summary>
/// <param name="SubjectType">The registered subject type.</param>
public sealed record GetKpiMetricsQuery(string SubjectType) : IQuery<Result<List<KpiMetricDto>>>;

/// <summary>Lists the metrics for the subject type.</summary>
public sealed class GetKpiMetricsQueryHandler(IEnumerable<IKpiMetric> metrics)
    : IQueryHandler<GetKpiMetricsQuery, Result<List<KpiMetricDto>>>
{
    private readonly HashSet<string> _computed = metrics.Select(m => m.Descriptor.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public Task<Result<List<KpiMetricDto>>> Handle(GetKpiMetricsQuery request, CancellationToken cancellationToken)
    {
        var subjectType = KpiSubjectTypes.Resolve(request.SubjectType);
        if (subjectType.IsFailure)
            return Task.FromResult(Result.Failure<List<KpiMetricDto>>(subjectType.Error));

        var available = KpiMetrics.For(subjectType.Value.Key)
            .Where(m => _computed.Contains(m.Code))
            .Select(KpiMetricDto.From)
            .ToList();

        return Task.FromResult(Result.Success(available));
    }
}

/// <summary>
/// A metric a KPI can take its values from.
/// </summary>
/// <param name="Code">The metric's code, as a KPI's source names it.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Description">What it measures and how.</param>
/// <param name="Unit">The unit a value is in, offered as the KPI's suffix.</param>
/// <param name="Direction">Which way is better, offered as the KPI's direction.</param>
/// <param name="Kind">What sort of quantity it measures.</param>
/// <param name="SupportedWindows">The windows it can be measured over.</param>
/// <param name="DefaultWindow">The window offered when it is chosen.</param>
/// <param name="DefaultSampling">
/// For a metric measured over a sample of items, the sampling offered when it is chosen; null for a metric that takes
/// no sampling.
/// </param>
public sealed record KpiMetricDto(
    string Code,
    string Name,
    string Description,
    string? Unit,
    KpiTargetDirection Direction,
    KpiMetricKind Kind,
    IReadOnlyList<KpiWindowKind> SupportedWindows,
    KpiMeasurementWindowDto DefaultWindow,
    KpiSamplingDto? DefaultSampling)
{
    /// <summary>The metric as registered.</summary>
    public static KpiMetricDto From(KpiMetricDescriptor descriptor) => new(
        descriptor.Code,
        descriptor.Name,
        descriptor.Description,
        descriptor.Unit,
        descriptor.Direction,
        descriptor.Kind,
        [.. descriptor.SupportedWindows.Order()],
        KpiMeasurementWindowDto.From(descriptor.DefaultWindow),
        KpiSamplingDto.FromOrNull(descriptor.DefaultSampling));
}
