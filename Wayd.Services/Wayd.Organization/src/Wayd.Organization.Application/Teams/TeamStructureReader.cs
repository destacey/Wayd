using NodaTime;
using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Organization.Application.Teams;

/// <summary>Fills in a <see cref="TeamStructure"/> once its memberships are known.</summary>
internal static class TeamStructureReader
{
    /// <param name="memberships">The memberships beneath the root, which name every other team in the structure.</param>
    /// <param name="from">The first day operating models are wanted for.</param>
    /// <param name="to">The last day operating models are wanted for.</param>
    public static async Task<TeamStructure> Read(
        IOrganizationDbContext dbContext,
        Guid rootId,
        IReadOnlyList<TeamStructureMembership> memberships,
        LocalDate from,
        LocalDate to,
        CancellationToken cancellationToken)
    {
        HashSet<Guid> teamIds = [rootId, .. memberships.Select(m => m.ChildId)];

        var teams = (await dbContext.BaseTeams
                .Where(t => teamIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Key, t.Code, t.Name, t.Type, t.ActiveDate, t.InactiveDate })
                .ToListAsync(cancellationToken))
            .Select(t => new TeamStructureTeam(t.Id, t.Key, t.Code.Value, t.Name, t.Type, t.ActiveDate, t.InactiveDate))
            .ToList();

        var sizingPeriods = (await dbContext.Teams
                .Where(t => teamIds.Contains(t.Id))
                .SelectMany(t => t.OperatingModels, (team, model) => new
                {
                    TeamId = team.Id,
                    model.DateRange.Start,
                    model.DateRange.End,
                    model.SizingMethod,
                })
                .Where(x => x.Start <= to && (x.End == null || from <= x.End))
                .ToListAsync(cancellationToken))
            .Select(x => new TeamSizingPeriod(x.TeamId, x.Start, x.End, x.SizingMethod))
            .ToList();

        return new TeamStructure(rootId, teams, memberships, sizingPeriods);
    }
}
