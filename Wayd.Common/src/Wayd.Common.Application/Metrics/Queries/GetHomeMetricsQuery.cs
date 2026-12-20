using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Metrics.Queries;

/// <summary>
/// The metrics each record's set shows on the home page, in the set's order, each computed as the record's own page
/// computes it. A record the caller cannot read, or that does not exist, is left out.
/// </summary>
/// <param name="SubjectType">The records' registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectIds">The records' ids.</param>
public sealed record GetHomeMetricsQuery(string SubjectType, IReadOnlyCollection<Guid> SubjectIds)
    : IQuery<Result<Dictionary<Guid, List<HomeMetricDto>>>>;

/// <summary>
/// Reads every record's saved set at once, then asks the subject type for each record and computes the metrics its
/// set marks for the home page.
/// </summary>
public sealed class GetHomeMetricsQueryHandler(
    IKpisDbContext dbContext,
    MetricSubjectResolver resolver,
    ISettings<SprintMetricsSettings> sprintMetrics,
    IEnumerable<IMetricCalculator> calculators)
    : IQueryHandler<GetHomeMetricsQuery, Result<Dictionary<Guid, List<HomeMetricDto>>>>
{
    private readonly IKpisDbContext _dbContext = dbContext;
    private readonly MetricSubjectResolver _resolver = resolver;
    private readonly ISettings<SprintMetricsSettings> _sprintMetrics = sprintMetrics;
    private readonly IReadOnlyList<IMetricCalculator> _calculators = [.. calculators];

    /// <summary>
    /// The home metrics by record id. A record whose set marks nothing for the home page has an empty list; a saved
    /// metric <see cref="MetricCatalogue"/> no longer knows is left out, as its page leaves it out.
    /// </summary>
    public async Task<Result<Dictionary<Guid, List<HomeMetricDto>>>> Handle(GetHomeMetricsQuery request, CancellationToken cancellationToken)
    {
        var homeMetrics = new Dictionary<Guid, List<HomeMetricDto>>();
        var subjectIds = request.SubjectIds.Distinct().ToList();
        if (subjectIds.Count == 0)
            return homeMetrics;

        var resolvedSubjects = new List<ResolvedMetricSubject>(subjectIds.Count);
        foreach (var subjectId in subjectIds)
        {
            var resolved = await _resolver.Resolve(request.SubjectType, subjectId, cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Dictionary<Guid, List<HomeMetricDto>>>(resolved.Error);
            if (resolved.Value is { } subject)
                resolvedSubjects.Add(subject);
        }

        if (resolvedSubjects.Count == 0)
            return homeMetrics;

        var setIds = resolvedSubjects.Select(s => MetricSet.IdFor(s.SubjectType, s.SubjectId)).ToList();
        var saved = await _dbContext.MetricSets
            .AsNoTracking()
            .Where(s => setIds.Contains(s.Id))
            .Select(s => new { s.SubjectId, s.Metrics })
            .ToDictionaryAsync(s => s.SubjectId, s => s.Metrics, cancellationToken);
        var sprintMetrics = await _sprintMetrics.Get(cancellationToken);

        foreach (var subject in resolvedSubjects)
        {
            var metrics = MetricSetValues.Read(saved.GetValueOrDefault(subject.SubjectId) ?? subject.Subject.DefaultChoices, sprintMetrics)
                .Where(m => m.Choice.ShowOnHome)
                .ToList();

            var values = metrics.Count == 0
                ? []
                : await MetricSetValues.Compute(subject, [.. metrics.Select(m => m.Computation)], _calculators, cancellationToken);

            homeMetrics[subject.SubjectId] = [.. metrics.Zip(values, (m, value) => new HomeMetricDto
            {
                Metric = MetricSetReading.ToDto(m.Choice, m.Computation.Metric, subject.Subject, sprintMetrics),
                Value = value,
            })];
        }

        return homeMetrics;
    }
}
