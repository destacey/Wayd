using Wayd.Common.Application.Kpis.Dtos;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Metrics.Dtos;

/// <summary>
/// A record's metric set: the metrics it shows, in order, with how each is read, and the metrics it could add.
/// Returned by the get metric set endpoint.
/// </summary>
public sealed record MetricSetDto
{
    /// <summary>The registered subject type of the record, such as <c>organization.team</c>.</summary>
    public required string SubjectType { get; init; }

    /// <summary>The record's id.</summary>
    public required Guid SubjectId { get; init; }

    /// <summary>The record's name.</summary>
    public required string Name { get; init; }

    /// <summary>The record's short code or key, when it has one.</summary>
    public string? Code { get; init; }

    /// <summary>Whether you may change the record's metric set.</summary>
    public required bool CanManage { get; init; }

    /// <summary>
    /// Whether the record follows its default set, which changes with the record and the organization's defaults;
    /// false once it has saved a set of its own.
    /// </summary>
    public required bool IsDefault { get; init; }

    /// <summary>The metrics the record shows, in order.</summary>
    public required IReadOnlyList<MetricSetMetricDto> Metrics { get; init; }

    /// <summary>The metrics that apply to the record and are not in its set, by name: what it could add.</summary>
    public required IReadOnlyList<MetricOptionDto> Available { get; init; }
}

/// <summary>One metric in a record's metric set, with the settings it is read with.</summary>
public sealed record MetricSetMetricDto
{
    /// <summary>The metric's code.</summary>
    public required string Code { get; init; }

    /// <summary>What the metric is called.</summary>
    public required string Name { get; init; }

    /// <summary>What it measures and how.</summary>
    public required string Description { get; init; }

    /// <summary>What sort of quantity it measures.</summary>
    public required KpiMetricKind Kind { get; init; }

    /// <summary>What its values are counted in.</summary>
    public required MetricUnitDto Unit { get; init; }

    /// <summary>Whether the home page shows it as well as the record's own page.</summary>
    public required bool ShowOnHome { get; init; }

    /// <summary>
    /// Whether it applies to the record. A saved metric that no longer applies, such as predictability on a team that
    /// no longer runs Scrum, is kept in the set and marked, never removed.
    /// </summary>
    public required bool Applies { get; init; }

    /// <summary>The window it is computed over, chosen or its default; null for a metric with none.</summary>
    public MetricWindowDto? Window { get; init; }

    /// <summary>Whether the window is the metric's default, which follows any change to that default.</summary>
    public required bool WindowIsDefault { get; init; }

    /// <summary>The windows it may be set to; null for a metric with none.</summary>
    public MetricWindowSettingDto? WindowSetting { get; init; }

    /// <summary>How its items are sampled, chosen or its default; null for a metric that takes no sampling.</summary>
    public KpiSamplingDto? Sampling { get; init; }

    /// <summary>Whether the sampling is the metric's default, which follows any change to that default.</summary>
    public required bool SamplingIsDefault { get; init; }

    /// <summary>The metric's own sampling, which a set that chose none reads with; null for a metric that takes no sampling.</summary>
    public KpiSamplingDto? DefaultSampling { get; init; }
}

/// <summary>A metric a record could add to its set, with the settings it takes.</summary>
public sealed record MetricOptionDto
{
    /// <summary>The metric's code, as a set is saved with.</summary>
    public required string Code { get; init; }

    /// <summary>What the metric is called.</summary>
    public required string Name { get; init; }

    /// <summary>What it measures and how.</summary>
    public required string Description { get; init; }

    /// <summary>What sort of quantity it measures.</summary>
    public required KpiMetricKind Kind { get; init; }

    /// <summary>What its values are counted in.</summary>
    public required MetricUnitDto Unit { get; init; }

    /// <summary>The windows it may be set to and its default; null for a metric with none.</summary>
    public MetricWindowSettingDto? WindowSetting { get; init; }

    /// <summary>The sampling it uses until one is chosen; null for a metric that takes no sampling.</summary>
    public KpiSamplingDto? DefaultSampling { get; init; }

    /// <summary>The metric as a record could add it.</summary>
    public static MetricOptionDto From(MetricDescriptor metric, SprintMetricsSettings sprintMetrics) => new()
    {
        Code = metric.Code,
        Name = metric.Name,
        Description = metric.Description,
        Kind = metric.Kind,
        Unit = MetricUnitDto.From(metric.Unit),
        WindowSetting = MetricWindowSettingDto.FromOrNull(metric.Window, sprintMetrics),
        DefaultSampling = KpiSamplingDto.FromOrNull(metric.DefaultSampling),
    };
}

/// <summary>What a metric's values are counted in.</summary>
/// <param name="Label">A fixed unit, such as <c>days</c>; null when the values are counted in the record's sizing method, or have no unit.</param>
/// <param name="CountsInSizing">Whether values are amounts in the team's sizing method: story points, items, effort or size.</param>
/// <param name="FollowsSizing">Whether values are computed in the team's sizing method, as amounts or as a ratio of amounts.</param>
public sealed record MetricUnitDto(string? Label, bool CountsInSizing, bool FollowsSizing)
{
    /// <summary>The unit as registered.</summary>
    public static MetricUnitDto From(MetricUnit unit) => new(unit.Label, unit.CountsInSizing, unit.FollowsSizing);
}

/// <summary>The span a metric is computed over: the last <paramref name="Length"/> days or periods.</summary>
/// <param name="Length">How many days or periods.</param>
/// <param name="Unit">What the length counts: <c>Days</c>, ending today in the record's time zone, or <c>Periods</c>, the record's most recent completed sprints or cadence periods.</param>
public sealed record MetricWindowDto(int Length, MetricWindowUnit Unit)
{
    /// <summary>The window as given, or null for none.</summary>
    public static MetricWindowDto? FromOrNull(MetricWindow? window) => window is null ? null : new(window.Length, window.Unit);
}

/// <summary>The windows a metric may be set to.</summary>
/// <param name="Unit">What the window counts.</param>
/// <param name="MinLength">The shortest it may be set to.</param>
/// <param name="MaxLength">The longest it may be set to.</param>
/// <param name="DefaultLength">The length it takes until one is chosen.</param>
/// <param name="FollowsSprintWindow">Whether the default length is the organization's sprint window, and follows it.</param>
public sealed record MetricWindowSettingDto(MetricWindowUnit Unit, int MinLength, int MaxLength, int DefaultLength, bool FollowsSprintWindow)
{
    /// <summary>The setting as registered, with its default worked out, or null for none.</summary>
    public static MetricWindowSettingDto? FromOrNull(MetricWindowSetting? setting, SprintMetricsSettings sprintMetrics) =>
        setting is null
            ? null
            : new(setting.Unit, setting.MinLength, setting.MaxLength, setting.Default(sprintMetrics).Length, setting.FollowsSprintWindow);
}
