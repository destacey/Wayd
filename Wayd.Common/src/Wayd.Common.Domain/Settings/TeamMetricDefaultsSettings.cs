using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Settings;

/// <summary>
/// The organization's default team metric set for each methodology: the metrics a team shows, and their order, until
/// it saves a set of its own.
/// </summary>
/// <remarks>
/// A methodology the organization has not chosen for follows the default set the catalogue ships
/// (<see cref="MetricCatalogue.DefaultTeamSet"/>). Only membership and order are chosen here: every metric that
/// applies to a methodology stays available to its teams, in the default set or not.
/// </remarks>
public sealed record TeamMetricDefaultsSettings : ISettingsSection<TeamMetricDefaultsSettings>
{
    /// <summary>The fewest metrics a chosen default set may hold: a team with none would show no metrics at all.</summary>
    public const int MinMetrics = 1;

    /// <summary>The section's stored key. Permanent: renaming it orphans the saved values.</summary>
    public static string Key => "teamMetricDefaults";

    /// <summary>The methodologies the organization has chosen a default set for, at most one entry each.</summary>
    /// <remarks>Never null: a null given, or read from storage, is an empty list.</remarks>
    public IReadOnlyList<MethodologyMetricSet> Methodologies { get; init => field = value ?? []; } = [];

    /// <summary>The organization's choice for <paramref name="methodology"/>; null while it follows the catalogue.</summary>
    public MethodologyMetricSet? For(Methodology methodology) =>
        Methodologies.FirstOrDefault(s => s.Methodology == methodology);

    /// <summary>These settings with <paramref name="set"/> replacing any choice for its methodology.</summary>
    public TeamMetricDefaultsSettings With(MethodologyMetricSet set)
    {
        ArgumentNullException.ThrowIfNull(set);

        return this with
        {
            Methodologies = [.. Methodologies.Where(s => s.Methodology != set.Methodology).Append(set).OrderBy(s => s.Methodology)],
        };
    }

    /// <summary>These settings with <paramref name="methodology"/> following the catalogue's default set again.</summary>
    public TeamMetricDefaultsSettings Without(Methodology methodology) =>
        this with { Methodologies = [.. Methodologies.Where(s => s.Methodology != methodology)] };

    /// <summary>
    /// The metrics a team of <paramref name="methodology"/> shows until it saves its own set, in order, from the
    /// metrics registered in <see cref="MetricCatalogue"/>.
    /// </summary>
    /// <param name="methodology">The team's methodology.</param>
    /// <param name="hasCadence">Whether the team has a reporting cadence, without which some metrics do not apply.</param>
    public IReadOnlyList<MetricDescriptor> DefaultTeamSet(Methodology methodology, bool hasCadence) =>
        DefaultTeamSet(methodology, hasCadence, MetricCatalogue.For(TeamMetricRule.SubjectType));

    /// <summary>
    /// The metrics a team of <paramref name="methodology"/> shows until it saves its own set, in order, chosen from
    /// <paramref name="metrics"/>.
    /// </summary>
    /// <remarks>
    /// The organization's choice in its order, less any metric that does not apply to the team, followed by any
    /// metric the choice never considered that the catalogue puts in the default set, in the catalogue's order.
    /// Without a choice, the catalogue's default set.
    /// </remarks>
    /// <param name="methodology">The team's methodology.</param>
    /// <param name="hasCadence">Whether the team has a reporting cadence, without which some metrics do not apply.</param>
    /// <param name="metrics">The metrics that apply to teams, with unique codes.</param>
    public IReadOnlyList<MetricDescriptor> DefaultTeamSet(
        Methodology methodology, bool hasCadence, IReadOnlyCollection<MetricDescriptor> metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        var applicable = metrics.Where(m => m.AppliesToTeam(methodology, hasCadence)).ToList();
        var shipped = applicable
            .Select(m => (Metric: m, Position: m.DefaultPosition(methodology, hasCadence)))
            .Where(p => p.Position is not null)
            .OrderBy(p => p.Position)
            .Select(p => p.Metric);

        if (For(methodology) is not { } chosen)
            return [.. shipped];

        var byCode = applicable.ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);
        var considered = new HashSet<string>(chosen.Metrics.Concat(chosen.Excluded), StringComparer.OrdinalIgnoreCase);

        return
        [
            .. chosen.Metrics.Select(code => byCode.GetValueOrDefault(code)).OfType<MetricDescriptor>(),
            .. shipped.Where(m => !considered.Contains(m.Code)),
        ];
    }

    /// <summary>
    /// Compares the methodologies' choices in order, so a section read back from storage equals the one saved and a
    /// save that changes nothing is recognized.
    /// </summary>
    public bool Equals(TeamMetricDefaultsSettings? other) =>
        other is not null && Methodologies.SequenceEqual(other.Methodologies);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var set in Methodologies)
            hash.Add(set);
        return hash.ToHashCode();
    }
}
