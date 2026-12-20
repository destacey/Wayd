using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;
using Wayd.Organization.Domain;

namespace Wayd.Organization.Application.Teams;

/// <summary>
/// A team's metric set: who may read and change it, the default set it follows until it saves its own, and the
/// metrics that apply to it.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Teams only.</strong> A team of teams shares the subject type but has no operating model to work a default
/// set out from, so it is reported as not found.
/// </para>
/// <para>
/// <strong>Reading</strong> needs the Teams View permission; <strong>changing</strong> needs what changing the team's
/// KPIs needs: membership, in any role, of the team or of any team of teams above it today.
/// </para>
/// <para>
/// <strong>The default set</strong> is the organization's default set for the methodology of the operating model in
/// effect now, and whether it has a reporting cadence, so a methodology change changes it. A team with no operating
/// model in effect has an empty default set.
/// </para>
/// <para>
/// <strong>A metric applies</strong> while any operating model the team has had, up to today in that model's own time
/// zone, is one it applies to, as a team's sprint metrics stay once it has run Scrum.
/// </para>
/// </remarks>
public sealed class TeamMetricSubjectType(
    IOrganizationDbContext dbContext,
    ICurrentPrincipal currentPrincipal,
    ISystemCalendar systemCalendar,
    IDateTimeProvider dateTimeProvider,
    ISettings<TeamMetricDefaultsSettings> defaults) : IMetricSubjectType
{
    private readonly IOrganizationDbContext _dbContext = dbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ISettings<TeamMetricDefaultsSettings> _defaults = defaults;

    /// <inheritdoc/>
    public string SubjectType => OrganizationKpiSubjects.Team.Key;

    /// <inheritdoc/>
    public async Task<MetricSubject?> Resolve(Guid subjectId, CancellationToken cancellationToken)
    {
        if (!await _currentPrincipal.HoldsPermission(TeamAuthorization.ViewPermission, cancellationToken))
            return null;

        var team = await _dbContext.Teams
            .Where(t => t.Id == subjectId)
            .Select(t => new { t.Name, Code = t.Code.Value })
            .FirstOrDefaultAsync(cancellationToken);
        if (team is null)
            return null;

        var models = await _dbContext.Teams
            .Where(t => t.Id == subjectId)
            .SelectMany(t => t.OperatingModels)
            .Select(m => new TeamSchedulePeriodDto(m.DateRange.Start, m.DateRange.End, m.TimeZone, m.CommitmentGraceDays, m.SizingMethod)
            {
                Methodology = m.Methodology,
                Cadence = m.Cadence,
            })
            .ToListAsync(cancellationToken);
        models = [.. models.OrderBy(m => m.Start)];

        var today = await _systemCalendar.Today(cancellationToken);
        var employeeId = await _currentPrincipal.GetEmployeeId(cancellationToken);
        var canManage = employeeId is { } id
            && await TeamHierarchyMembership.IsMemberOfTeamOrAbove(_dbContext, subjectId, id, today, cancellationToken);

        var metrics = MetricCatalogue.For(TeamMetricRule.SubjectType);
        // Each model's own zone decides whether it has begun, as InEffectAt does, so a model in effect is never left
        // out of the team's history.
        var now = _dateTimeProvider.Now;
        var history = models.Where(m => m.Start <= now.InZone(m.Zone()).Date).ToList();
        var applicable = metrics
            .Where(metric => history.Any(m => metric.AppliesToTeam(m.Methodology, m.Cadence is not null)))
            .ToList();

        IReadOnlyList<MetricDescriptor> defaultSet = [];
        if (models.InEffectAt(now) is { } current)
        {
            var settings = await _defaults.Get(cancellationToken);
            defaultSet = settings.DefaultTeamSet(current.Methodology, current.Cadence is not null, metrics);
        }

        return new MetricSubject(team.Name, team.Code, canManage, defaultSet, applicable);
    }
}
