using NodaTime;
using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Organization.Application.Teams;

/// <summary>
/// Where every team is by <see cref="TeamRelationships.Current"/> relationships: an open team in the team of teams it is in
/// today, and a closed one in the last it was in.
/// </summary>
internal sealed class CurrentTeamHierarchy
{
    private readonly LocalDate _today;
    private readonly Dictionary<Guid, LocalDate?> _inactiveDates;
    private readonly Dictionary<Guid, Guid> _parents;

    private CurrentTeamHierarchy(LocalDate today, Dictionary<Guid, LocalDate?> inactiveDates, Dictionary<Guid, Guid> parents)
    {
        _today = today;
        _inactiveDates = inactiveDates;
        _parents = parents;
    }

    /// <summary>Reads every team and membership; teams number in the hundreds.</summary>
    public static async Task<CurrentTeamHierarchy> Load(IOrganizationDbContext dbContext, LocalDate today, CancellationToken cancellationToken)
    {
        var inactiveDates = await dbContext.BaseTeams
            .Select(t => new { t.Id, t.InactiveDate })
            .ToDictionaryAsync(t => t.Id, t => t.InactiveDate, cancellationToken);

        var memberships = (await dbContext.BaseTeams
                .SelectMany(t => t.ParentMemberships)
                .Where(m => !m.IsDeleted && m.DateRange.Start <= today)
                .Select(m => new { m.SourceId, m.TargetId, m.DateRange.Start, m.DateRange.End })
                .ToListAsync(cancellationToken))
            .Select(m => new TeamStructureMembership(m.SourceId, m.TargetId, m.Start, m.End));

        // Closing a team requires its memberships to have ended, so a closed team is never in one today.
        var parents = memberships
            .GroupBy(m => m.ChildId)
            .Select(g => (TeamId: g.Key, Latest: g.MaxBy(m => m.Start)!))
            .Where(x => x.Latest.IncludesDate(today) || inactiveDates.GetValueOrDefault(x.TeamId) is not null)
            .ToDictionary(x => x.TeamId, x => x.Latest.ParentId);

        return new CurrentTeamHierarchy(today, inactiveDates, parents);
    }

    /// <summary>Whether the team exists.</summary>
    public bool Contains(Guid teamId) => _inactiveDates.ContainsKey(teamId);

    /// <summary>The memberships of every team beneath <paramref name="rootId"/>, each as covering every day.</summary>
    public List<TeamStructureMembership> MembershipsBeneath(Guid rootId)
    {
        var children = _parents.ToLookup(x => x.Value, x => x.Key);
        List<TeamStructureMembership> memberships = [];
        HashSet<Guid> seen = [rootId];
        var pending = new Queue<Guid>([rootId]);

        // Two closed teams of teams may each have been the other's last parent, so a team already met is not walked again.
        while (pending.TryDequeue(out var parentId))
        {
            foreach (var childId in children[parentId].Where(seen.Add))
            {
                memberships.Add(new TeamStructureMembership(childId, parentId, LocalDate.MinIsoValue, null));
                pending.Enqueue(childId);
            }
        }

        return memberships;
    }

    /// <summary>
    /// The team, and the day, whose dated owner is this team's current one: the first open team going up, today; or, when
    /// all of them have closed, the topmost on its last day.
    /// </summary>
    public (Guid TeamId, LocalDate Date) OwnerSource(Guid teamId)
    {
        var current = teamId;
        HashSet<Guid> seen = [teamId];
        while (_inactiveDates.GetValueOrDefault(current) is not null && _parents.TryGetValue(current, out var parentId) && seen.Add(parentId))
            current = parentId;

        return (current, _inactiveDates.GetValueOrDefault(current) is { } closed ? LocalDate.Min(closed, _today) : _today);
    }
}
