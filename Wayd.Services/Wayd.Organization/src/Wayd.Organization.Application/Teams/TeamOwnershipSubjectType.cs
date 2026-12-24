using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Organization.Domain;

namespace Wayd.Organization.Application.Teams;

/// <summary>
/// Who may set the business organization that owns a team or a team of teams, and which team of teams it was beneath on
/// each day.
/// </summary>
/// <remarks>
/// <strong>Reading</strong> needs the Teams View permission; <strong>setting</strong> needs the Teams Update permission,
/// as changing the team does. The hierarchy is the team's dated memberships, so a team inherits its owner only on the
/// days it is beneath a team of teams.
/// </remarks>
public sealed class TeamOwnershipSubjectType(IOrganizationDbContext dbContext, ICurrentPrincipal currentPrincipal) : IOwnershipSubjectType
{
    private readonly IOrganizationDbContext _dbContext = dbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <inheritdoc/>
    public OwnershipSubjectTypeDescriptor Descriptor => OrganizationOwnershipSubjects.Team;

    /// <inheritdoc/>
    public async Task<OwnershipSubjectAccess?> Resolve(Guid subjectId, CancellationToken cancellationToken)
    {
        if (!await _currentPrincipal.HoldsPermission(TeamAuthorization.ViewPermission, cancellationToken))
            return null;

        var name = await _dbContext.BaseTeams
            .Where(t => t.Id == subjectId)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(cancellationToken);

        return name is null
            ? null
            : new OwnershipSubjectAccess(name, await _currentPrincipal.HoldsPermission(TeamAuthorization.UpdatePermission, cancellationToken));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<OwnershipParentPeriod>> GetParentPeriods(
        IReadOnlyCollection<Guid> subjectIds, LocalDate from, LocalDate to, CancellationToken cancellationToken)
    {
        var memberships = await _dbContext.BaseTeams
            .Where(t => subjectIds.Contains(t.Id))
            .SelectMany(t => t.ParentMemberships)
            .Where(m => !m.IsDeleted
                && m.DateRange.Start <= to
                && (m.DateRange.End == null || from <= m.DateRange.End))
            .Select(m => new { m.SourceId, m.TargetId, m.DateRange.Start, m.DateRange.End })
            .ToListAsync(cancellationToken);

        return [.. memberships.Select(m => new OwnershipParentPeriod(m.SourceId, Descriptor, m.TargetId, m.Start, m.End))];
    }
}
