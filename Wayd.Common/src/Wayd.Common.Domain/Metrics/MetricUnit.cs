using Ardalis.GuardClauses;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// What a metric's values are counted in: a fixed unit such as days, the unit of the team's sizing method, or none
/// for a ratio.
/// </summary>
public sealed record MetricUnit
{
    private MetricUnit(string? label, bool followsSizing)
    {
        Label = label;
        FollowsSizing = followsSizing;
    }

    /// <summary>The fixed unit's label, such as "days"; null when the unit follows sizing or there is none.</summary>
    public string? Label { get; }

    /// <summary>
    /// Whether values are counted in the unit of the team's sizing method: story points, items, effort or size. A
    /// team's sizing method is dated, so the unit can differ between two values of the same metric.
    /// </summary>
    public bool FollowsSizing { get; }

    /// <summary>Values counted in the team's sizing method.</summary>
    public static MetricUnit Sizing { get; } = new(null, true);

    /// <summary>Values with no unit, such as a ratio.</summary>
    public static MetricUnit None { get; } = new(null, false);

    /// <summary>Values always counted in <paramref name="label"/>, such as "days".</summary>
    public static MetricUnit Fixed(string label) =>
        new(Guard.Against.NullOrWhiteSpace(label, nameof(label)).Trim(), false);
}
