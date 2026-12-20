namespace Wayd.Common.Application.Metrics.Dtos;

/// <summary>One metric a record's set shows on the home page, with its value.</summary>
public sealed record HomeMetricDto
{
    /// <summary>The metric, with the settings the record reads it with.</summary>
    public required MetricSetMetricDto Metric { get; init; }

    /// <summary>The metric's value, computed as the record's own page computes it.</summary>
    public required MetricValueDto Value { get; init; }
}
