using NodaTime;

namespace Wayd.Organization.Application.Teams;

/// <summary>
/// Whether an employee is a member, in any role, of a team or of any team of teams above it as the hierarchy stands
/// on a day: the rule that decides who may change a team's KPIs and its metrics.
/// </summary>
internal static class TeamHierarchyMembership
{
    /// <summary>
    /// The deepest chain of teams of teams walked. Well beyond any real hierarchy; it stops a cycle a bad import left
    /// in the memberships from looping.
    /// </summary>
    private const int MaxDepth = 32;

    /// <summary>Whether <paramref name="employeeId"/> is a member of <paramref name="teamId"/> or a team of teams above it on <paramref name="asOf"/>.</summary>
    public static async Task<bool> IsMemberOfTeamOrAbove(
        IOrganizationDbContext dbContext, Guid teamId, Guid employeeId, LocalDate asOf, CancellationToken cancellationToken)
    {
        var chain = new List<Guid> { teamId };
        var current = teamId;

        while (chain.Count < MaxDepth)
        {
            var parentId = await dbContext.BaseTeams
                .Where(t => t.Id == current)
                .SelectMany(t => t.ParentMemberships)
                .Where(pm => pm.DateRange.Start <= asOf && (pm.DateRange.End == null || pm.DateRange.End >= asOf))
                .Select(pm => (Guid?)pm.TargetId)
                .FirstOrDefaultAsync(cancellationToken);

            if (parentId is not { } parent || chain.Contains(parent))
                break;

            chain.Add(parent);
            current = parent;
        }

        return await dbContext.BaseTeams
            .Where(t => chain.Contains(t.Id))
            .AnyAsync(t => t.Members.Any(m => m.EmployeeId == employeeId), cancellationToken);
    }
}
