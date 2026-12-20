using Wayd.Common.Application.Kpis.Dtos;
using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Metrics.Queries;

/// <summary>
/// A record's metric set: its saved set, or its default set while it has none. Null when the caller cannot read the
/// record or it does not exist.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
public sealed record GetMetricSetQuery(string SubjectType, Guid SubjectId) : IQuery<Result<MetricSetDto?>>;

/// <summary>Asks the subject type for the record, then reads its saved set.</summary>
public sealed class GetMetricSetQueryHandler(
    IKpisDbContext dbContext,
    MetricSubjectResolver resolver,
    ISettings<SprintMetricsSettings> sprintMetrics)
    : IQueryHandler<GetMetricSetQuery, Result<MetricSetDto?>>
{
    private readonly IKpisDbContext _dbContext = dbContext;
    private readonly MetricSubjectResolver _resolver = resolver;
    private readonly ISettings<SprintMetricsSettings> _sprintMetrics = sprintMetrics;

    /// <inheritdoc/>
    public async Task<Result<MetricSetDto?>> Handle(GetMetricSetQuery request, CancellationToken cancellationToken)
    {
        var resolved = await _resolver.Resolve(request.SubjectType, request.SubjectId, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure<MetricSetDto?>(resolved.Error);
        if (resolved.Value is not { } subject)
            return Result.Success<MetricSetDto?>(null);

        var id = MetricSet.IdFor(subject.SubjectType, subject.SubjectId);
        var saved = await _dbContext.MetricSets
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => s.Metrics)
            .FirstOrDefaultAsync(cancellationToken);

        var sprintMetrics = await _sprintMetrics.Get(cancellationToken);
        return Result.Success<MetricSetDto?>(MetricSetReading.ToDto(subject, saved, sprintMetrics));
    }
}

/// <summary>Reading a record's metric set as the API returns it.</summary>
public static class MetricSetReading
{
    /// <summary>
    /// The record's set: <paramref name="saved"/> when it has one, less any metric <see cref="MetricCatalogue"/> no
    /// longer knows, otherwise its default set.
    /// </summary>
    public static MetricSetDto ToDto(ResolvedMetricSubject subject, IReadOnlyList<MetricChoice>? saved, SprintMetricsSettings sprintMetrics)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(sprintMetrics);

        var choices = saved ?? subject.Subject.DefaultChoices;
        var metrics = choices
            .Select(c => (Choice: c, Metric: MetricCatalogue.Resolve(c.Code)))
            .Where(p => p.Metric.IsSuccess)
            .Select(p => ToDto(p.Choice, p.Metric.Value, subject.Subject, sprintMetrics))
            .ToList();

        var chosen = new HashSet<string>(metrics.Select(m => m.Code), StringComparer.OrdinalIgnoreCase);
        var available = subject.Subject.Applicable
            .Where(m => !chosen.Contains(m.Code))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Code, StringComparer.Ordinal)
            .Select(m => MetricOptionDto.From(m, sprintMetrics))
            .ToList();

        return new MetricSetDto
        {
            SubjectType = subject.SubjectType,
            SubjectId = subject.SubjectId,
            Name = subject.Subject.Name,
            Code = subject.Subject.Code,
            CanManage = subject.Subject.CanManage,
            IsDefault = saved is null,
            Metrics = metrics,
            Available = available,
        };
    }

    /// <summary>One metric of a record's set, with the settings <paramref name="choice"/> reads it with.</summary>
    public static MetricSetMetricDto ToDto(MetricChoice choice, MetricDescriptor metric, MetricSubject subject, SprintMetricsSettings sprintMetrics) => new()
    {
        Code = metric.Code,
        Name = metric.Name,
        Description = metric.Description,
        Kind = metric.Kind,
        Unit = MetricUnitDto.From(metric.Unit),
        ShowOnHome = choice.ShowOnHome,
        Applies = subject.Applies(metric),
        Window = MetricWindowDto.FromOrNull(choice.Window ?? metric.Window?.Default(sprintMetrics)),
        WindowIsDefault = choice.Window is null,
        WindowSetting = MetricWindowSettingDto.FromOrNull(metric.Window, sprintMetrics),
        Sampling = KpiSamplingDto.FromOrNull(choice.Sampling ?? metric.DefaultSampling),
        SamplingIsDefault = choice.Sampling is null,
        DefaultSampling = KpiSamplingDto.FromOrNull(metric.DefaultSampling),
    };
}
