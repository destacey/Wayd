using Wayd.Common.Application.Models;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Organization.Application.Teams.Queries;

/// <summary>
/// The team graphs a business organization owns today, each as its top team, by name. What the organizations beneath it
/// own is not included, nor is a team whose last active day has passed. Null when no organization has the id or key.
/// </summary>
/// <param name="IdOrKey">The business organization's id or key.</param>
public sealed record GetOwnedTeamsQuery(IdOrKey IdOrKey) : IQuery<IReadOnlyList<OwnedTeamDto>?>;

public sealed class GetOwnedTeamsQueryHandler(
    IOrganizationDbContext organizationDbContext,
    IBusinessOrganizationsDbContext businessOrganizationsDbContext,
    TeamOwnerReader teamOwners,
    ISystemCalendar systemCalendar) : IQueryHandler<GetOwnedTeamsQuery, IReadOnlyList<OwnedTeamDto>?>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly IBusinessOrganizationsDbContext _businessOrganizationsDbContext = businessOrganizationsDbContext;
    private readonly TeamOwnerReader _teamOwners = teamOwners;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<IReadOnlyList<OwnedTeamDto>?> Handle(GetOwnedTeamsQuery request, CancellationToken cancellationToken)
    {
        var organizationId = await _businessOrganizationsDbContext.BusinessOrganizations
            .Where(request.IdOrKey.CreateFilter<BusinessOrganization>())
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (organizationId is null)
            return null;

        var today = await _systemCalendar.Today(cancellationToken);
        var tops = await _organizationDbContext.BaseTeams
            .AsNoTracking()
            // Not IsActive, which a deactivation planned for a later day clears at once.
            .Where(t => (t.InactiveDate == null || today <= t.InactiveDate)
                && !t.ParentMemberships.Any(m => !m.IsDeleted
                    && m.DateRange.Start <= today
                    && (m.DateRange.End == null || today <= m.DateRange.End)))
            .Select(t => new { t.Id, t.Key, t.Name, t.Code, t.Type })
            .ToListAsync(cancellationToken);

        var owners = await _teamOwners.OwnersOn([.. tops.Select(t => t.Id)], today, cancellationToken);

        return [.. tops
            .Where(t => owners.TryGetValue(t.Id, out var owner) && owner.Organization.Id == organizationId)
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Key)
            .Select(t => new OwnedTeamDto
            {
                Id = t.Id,
                Key = t.Key,
                Name = t.Name,
                Code = t.Code.Value,
                Type = t.Type.GetDisplayName(),
                IsOwnerSet = owners[t.Id].IsSet,
            })];
    }
}
