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

    /// <summary>
    /// These settings with <paramref name="included"/>, in order, as the default set of <paramref name="methodology"/>,
    /// and every other metric in <paramref name="metrics"/> that applies to it recorded as left out.
    /// </summary>
    /// <remarks>
    /// A code in the methodology's earlier choice that <paramref name="metrics"/> does not hold, such as one from a
    /// module switched off, is carried over: in the set at the position it held, or left out. Saving with the module
    /// off would otherwise forget where the admin put it, and a metric they left out would return with the module.
    /// </remarks>
    /// <param name="methodology">The methodology the set is for.</param>
    /// <param name="included">The metrics in the set, in the order teams show them; each applies to the methodology.</param>
    /// <param name="metrics">Every metric that applies to teams, with unique codes.</param>
    public TeamMetricDefaultsSettings Choose(
        Methodology methodology, IReadOnlyList<MetricDescriptor> included, IReadOnlyCollection<MetricDescriptor> metrics)
    {
        ArgumentNullException.ThrowIfNull(included);
        ArgumentNullException.ThrowIfNull(metrics);

        var known = new HashSet<string>(metrics.Select(m => m.Code), StringComparer.OrdinalIgnoreCase);
        var previous = For(methodology);

        var chosen = included.Select(m => m.Code).ToList();
        if (previous is not null)
        {
            for (var i = 0; i < previous.Metrics.Count; i++)
            {
                if (!known.Contains(previous.Metrics[i]))
                    chosen.Insert(Math.Min(i, chosen.Count), previous.Metrics[i]);
            }
        }

        var excluded = metrics
            .Where(m => m.TeamRules.Any(r => r.Methodology == methodology))
            .Select(m => m.Code)
            .Concat(previous?.Excluded.Where(code => !known.Contains(code)) ?? [])
            .Except(chosen, StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal)
            .ToList();

        return With(new MethodologyMetricSet { Methodology = methodology, Metrics = chosen, Excluded = excluded });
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
    /// Without a choice, or when nothing in the choice applies to the team, the catalogue's default set: a team never
    /// shows no metrics because metrics changed after the choice was made.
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
            .Select(p => p.Metric)
            .ToList();

        if (For(methodology) is not { } chosen)
            return shipped;

        var byCode = applicable.ToDictionary(m => m.Code, StringComparer.OrdinalIgnoreCase);
        var considered = new HashSet<string>(chosen.Metrics.Concat(chosen.Excluded), StringComparer.OrdinalIgnoreCase);

        List<MetricDescriptor> set =
        [
            .. chosen.Metrics.Select(code => byCode.GetValueOrDefault(code)).OfType<MetricDescriptor>(),
            .. shipped.Where(m => !considered.Contains(m.Code)),
        ];

        return set.Count > 0 ? set : shipped;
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
