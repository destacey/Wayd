using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Metrics.Queries;

/// <summary>
/// The values of a record's metric set, one per metric in the set's order, each computed over the window and sampling
/// the set reads it with. Null when the caller cannot read the record or it does not exist.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
public sealed record GetMetricValuesQuery(string SubjectType, Guid SubjectId) : IQuery<Result<List<MetricValueDto>?>>;

/// <summary>
/// Asks the subject type for the record, reads its set as <see cref="GetMetricSetQuery"/> does, and hands each metric
/// to the calculator that computes it.
/// </summary>
public sealed class GetMetricValuesQueryHandler(
    IKpisDbContext dbContext,
    MetricSubjectResolver resolver,
    ISettings<SprintMetricsSettings> sprintMetrics,
    IEnumerable<IMetricCalculator> calculators)
    : IQueryHandler<GetMetricValuesQuery, Result<List<MetricValueDto>?>>
{
    private readonly IKpisDbContext _dbContext = dbContext;
    private readonly MetricSubjectResolver _resolver = resolver;
    private readonly ISettings<SprintMetricsSettings> _sprintMetrics = sprintMetrics;
    private readonly IReadOnlyList<IMetricCalculator> _calculators = [.. calculators];

    /// <summary>
    /// The values, with no value for a metric that no longer applies to the record or that no calculator computes. A
    /// saved metric <see cref="MetricCatalogue"/> no longer knows is left out, as the set leaves it out.
    /// </summary>
    public async Task<Result<List<MetricValueDto>?>> Handle(GetMetricValuesQuery request, CancellationToken cancellationToken)
    {
        var resolved = await _resolver.Resolve(request.SubjectType, request.SubjectId, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure<List<MetricValueDto>?>(resolved.Error);
        if (resolved.Value is not { } subject)
            return Result.Success<List<MetricValueDto>?>(null);

        var id = MetricSet.IdFor(subject.SubjectType, subject.SubjectId);
        var saved = await _dbContext.MetricSets
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => s.Metrics)
            .FirstOrDefaultAsync(cancellationToken);
        var sprintMetrics = await _sprintMetrics.Get(cancellationToken);

        var metrics = MetricSetValues.Read(saved ?? subject.Subject.DefaultChoices, sprintMetrics)
            .Select(m => m.Computation)
            .ToList();

        return Result.Success<List<MetricValueDto>?>(
            await MetricSetValues.Compute(subject, metrics, _calculators, cancellationToken));
    }
}
