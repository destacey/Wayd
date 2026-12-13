using Ardalis.GuardClauses;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// What a module declares about one thing Wayd can calculate over a record's items: its code, what it is called, the
/// sort of quantity and its unit, the records it applies to, the settings it is read with and their defaults, and
/// where it sits in each methodology's default set.
/// </summary>
/// <remarks>
/// One entry per metric in <see cref="MetricCatalogue"/>, whether a record's page shows it, a KPI is computed from
/// it, or both. What a KPI needs on top, its direction and the windows it can be measured over, is a
/// <see cref="KpiMetricDescriptor"/> over this one.
/// <para>
/// Not a record, for the reason <see cref="KpiSubjectTypeDescriptor"/> is not: <see cref="MetricCatalogue"/> treats
/// re-registering the same instance as harmless and a second instance under one code as a conflict.
/// </para>
/// </remarks>
public sealed class MetricDescriptor
{
    /// <summary>The longest code a metric may have, as the columns that store one hold.</summary>
    public const int CodeMaxLength = 64;

    /// <param name="code">
    /// Stable identifier, persisted wherever the metric is chosen, such as <c>work.team-cycle-time</c>. <strong>Never
    /// change one after it ships</strong>: renaming it leaves everything that names it without a metric.
    /// </param>
    /// <param name="name">What the metric is called when choosing one.</param>
    /// <param name="description">What it measures and how, for someone choosing it.</param>
    /// <param name="kind">What sort of quantity it measures.</param>
    /// <param name="unit">What its values are counted in.</param>
    /// <param name="subjectTypes">The registered subject type keys it applies to.</param>
    /// <param name="teamRules">
    /// For a metric that applies to teams (<see cref="TeamMetricRule.SubjectType"/>): the methodologies it applies to,
    /// at least one and at most one rule each, and its place in each one's default set. Empty for any other metric.
    /// </param>
    /// <param name="defaultSampling">
    /// For a metric measured over a sample of items: the sampling used until one is chosen. Null for a metric that
    /// takes no sampling.
    /// </param>
    /// <param name="window">The window it takes as a setting on a page; null for a reading of the present, which has none.</param>
    /// <exception cref="ArgumentException">
    /// A required value is missing, the code is longer than <see cref="CodeMaxLength"/>, the default sampling is not
    /// valid, the metric applies to teams with no team rule or has team rules without applying to teams, or the team
    /// rules name an undefined methodology, repeat one, or give a position below 1.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined kind.</exception>
    public MetricDescriptor(
        string code,
        string name,
        string description,
        KpiMetricKind kind,
        MetricUnit unit,
        IReadOnlyCollection<string> subjectTypes,
        IReadOnlyCollection<TeamMetricRule>? teamRules = null,
        KpiSampling? defaultSampling = null,
        MetricWindowSetting? window = null)
    {
        if (defaultSampling?.Validate() is { } samplingError)
            throw new ArgumentException(samplingError, nameof(defaultSampling));

        Code = Guard.Against.NullOrWhiteSpace(code, nameof(code)).Trim();
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description)).Trim();
        Kind = Guard.Against.EnumOutOfRange(kind, nameof(kind));
        Unit = Guard.Against.Null(unit, nameof(unit));
        Guard.Against.NullOrEmpty(subjectTypes, nameof(subjectTypes));

        if (Code.Length > CodeMaxLength)
            throw new ArgumentException($"'{Code}' is longer than {CodeMaxLength} characters.", nameof(code));

        teamRules ??= [];
        var appliesToTeams = subjectTypes.Any(s => string.Equals(s?.Trim(), TeamMetricRule.SubjectType, StringComparison.OrdinalIgnoreCase));
        if (appliesToTeams && teamRules.Count == 0)
            throw new ArgumentException("A metric that applies to teams needs a team rule for each methodology it applies to.", nameof(teamRules));
        if (!appliesToTeams && teamRules.Count > 0)
            throw new ArgumentException("Only a metric that applies to teams takes team rules.", nameof(teamRules));
        if (teamRules.Any(r => r is null || !Enum.IsDefined(r.Methodology)))
            throw new ArgumentException("Every team rule must name a defined methodology.", nameof(teamRules));
        if (teamRules.GroupBy(r => r.Methodology).Any(g => g.Count() > 1))
            throw new ArgumentException("A metric has at most one team rule per methodology.", nameof(teamRules));
        if (teamRules.Any(r => r.DefaultPosition is < 1))
            throw new ArgumentException("A default position counts from 1.", nameof(teamRules));

        SubjectTypes = new HashSet<string>(subjectTypes.Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
        TeamRules = [.. teamRules.OrderBy(r => r.Methodology)];
        DefaultSampling = defaultSampling;
        Window = window;
    }

    /// <summary>Stable identifier persisted wherever the metric is chosen.</summary>
    public string Code { get; }

    /// <summary>What the metric is called.</summary>
    public string Name { get; }

    /// <summary>What it measures and how.</summary>
    public string Description { get; }

    /// <summary>What sort of quantity it measures.</summary>
    public KpiMetricKind Kind { get; }

    /// <summary>What its values are counted in.</summary>
    public MetricUnit Unit { get; }

    /// <summary>The subject type keys it applies to.</summary>
    public IReadOnlySet<string> SubjectTypes { get; }

    /// <summary>The methodologies it applies to on a team, one rule each, by methodology.</summary>
    public IReadOnlyList<TeamMetricRule> TeamRules { get; }

    /// <summary>
    /// The sampling used until one is chosen, for a metric measured over a sample of items; null for a metric that
    /// takes no sampling.
    /// </summary>
    public KpiSampling? DefaultSampling { get; }

    /// <summary>Whether how the metric samples its items can be chosen.</summary>
    public bool TakesSampling => DefaultSampling is not null;

    /// <summary>The window it takes as a setting on a page; null when it has none.</summary>
    public MetricWindowSetting? Window { get; }

    /// <summary>Whether it applies to records of the given subject type.</summary>
    public bool AppliesTo(string subjectType) => SubjectTypes.Contains(subjectType);

    /// <summary>
    /// Whether it applies to a team of <paramref name="methodology"/>, with or without a reporting cadence. Says
    /// nothing of the subject type: ask <see cref="AppliesTo"/> for that.
    /// </summary>
    public bool AppliesToTeam(Methodology methodology, bool hasCadence) =>
        RuleFor(methodology) is { } rule && rule.Allows(hasCadence);

    /// <summary>
    /// Its position, from 1, in the default set of a team of <paramref name="methodology"/>; null when it does not
    /// apply to such a team or is not in its default set.
    /// </summary>
    public int? DefaultPosition(Methodology methodology, bool hasCadence) =>
        RuleFor(methodology) is { } rule && rule.Allows(hasCadence) ? rule.DefaultPosition : null;

    private TeamMetricRule? RuleFor(Methodology methodology) => TeamRules.FirstOrDefault(r => r.Methodology == methodology);
}
