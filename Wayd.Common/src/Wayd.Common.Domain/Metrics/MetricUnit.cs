using Ardalis.GuardClauses;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// What a metric's values are counted in, and whether they depend on the team's sizing method: a fixed unit such as
/// days, the unit of the team's sizing method, a ratio of amounts in it, or none.
/// </summary>
public sealed record MetricUnit
{
    private MetricUnit(string? label, bool countsInSizing, bool followsSizing)
    {
        Label = label;
        CountsInSizing = countsInSizing;
        FollowsSizing = followsSizing;
    }

    /// <summary>The fixed unit's label, such as "days"; null when the unit is the team's sizing method or there is none.</summary>
    public string? Label { get; }

    /// <summary>
    /// Whether values are amounts in the team's sizing method, labelled by it: story points, items, effort or size.
    /// </summary>
    public bool CountsInSizing { get; }

    /// <summary>
    /// Whether values are computed in the team's sizing method, as amounts or as a ratio of amounts. A team's sizing
    /// method is dated, so two values of the same metric can be computed in different ones.
    /// </summary>
    public bool FollowsSizing { get; }

    /// <summary>Values that are amounts in the team's sizing method.</summary>
    public static MetricUnit Sizing { get; } = new(null, countsInSizing: true, followsSizing: true);

    /// <summary>Values that are a ratio of amounts in the team's sizing method, with no unit of their own.</summary>
    public static MetricUnit SizingRatio { get; } = new(null, countsInSizing: false, followsSizing: true);

    /// <summary>Values with no unit that do not depend on the team's sizing method.</summary>
    public static MetricUnit None { get; } = new(null, countsInSizing: false, followsSizing: false);

    /// <summary>Values always counted in <paramref name="label"/>, such as "days".</summary>
    public static MetricUnit Fixed(string label) =>
        new(Guard.Against.NullOrWhiteSpace(label, nameof(label)).Trim(), countsInSizing: false, followsSizing: false);
}
