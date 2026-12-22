using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Common.Application.Metrics.Dtos;

/// <summary>One metric of a record's set, computed as the set reads it.</summary>
public sealed record MetricValueDto
{
    /// <summary>The metric's code, as the record's metric set lists it.</summary>
    public required string Code { get; init; }

    /// <summary>
    /// The value in the metric's unit: a ratio as a fraction from 0 to 1, a duration in days, an amount in
    /// <see cref="SizingMethod"/>. Null when there is none, with <see cref="NoValueReason"/> saying why.
    /// </summary>
    public double? Value { get; init; }

    /// <summary>
    /// The sizing method an amount or ratio of amounts was computed in, which labels it: story points, effort, size or
    /// items. Null for a metric whose unit does not follow sizing.
    /// </summary>
    public SizingMethod? SizingMethod { get; init; }

    /// <summary>How many items, sprints or periods the value was computed over; null when it is not a sample.</summary>
    public int? SampleSize { get; init; }

    /// <summary>Why there is no value, such as no sprint completed in the window; null when there is one.</summary>
    public string? NoValueReason { get; init; }

    /// <summary>The DTO of <paramref name="value"/>.</summary>
    public static MetricValueDto From(MetricValue value) => new()
    {
        Code = value.Code,
        Value = value.Value,
        SizingMethod = value.SizingMethod,
        SampleSize = value.SampleSize,
        NoValueReason = value.NoValueReason,
    };
}
