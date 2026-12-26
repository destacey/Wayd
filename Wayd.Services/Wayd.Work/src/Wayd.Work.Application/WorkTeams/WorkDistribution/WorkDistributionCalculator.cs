using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.Requests.ProjectPortfolioManagement;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.WorkTeams.WorkDistribution;

/// <param name="ProjectId">The item's own project, or the one inherited from its parent.</param>
public sealed record WorkDistributionItem(Guid Id, Guid TeamId, string WorkTypeName, LocalDate DoneOn, Guid? ProjectId, double? StoryPoints, double? Effort, double? Size);

/// <summary>
/// Groups completed work items by one dimension in one measure. Pure: everything it needs is passed in.
/// </summary>
public static class WorkDistributionCalculator
{
    public const string NoProjectGroupId = "no-project";
    public const string MissingLevelGroupId = "missing-level";

    /// <param name="workItems">The items done in the range, each dated in <paramref name="calendar"/>.</param>
    /// <param name="structure">The team hierarchy by the relationships in <paramref name="options"/>.</param>
    /// <param name="owners">Needed for the business organization dimension, and used by no other.</param>
    /// <param name="historical">
    /// By current relationships, the hierarchy as it was, to tell which work is left out because its team has moved.
    /// </param>
    public static TeamWorkDistributionDto Calculate(
        WorkTeamNavigationDto team,
        LocalDate from,
        LocalDate to,
        TeamReportCalendar calendar,
        TeamStructure structure,
        IReadOnlyList<WorkDistributionItem> workItems,
        IReadOnlyDictionary<Guid, ProjectClassification> projects,
        WorkDistributionOptions options,
        WorkDistributionOwners? owners = null,
        TeamStructure? historical = null)
    {
        var byOwner = options.Dimension == WorkDistributionDimension.BusinessOrganization;
        if (byOwner)
            ArgumentNullException.ThrowIfNull(owners);

        var teamsById = structure.Teams.ToDictionary(t => t.Id);
        var parentEdges = structure.Memberships.ToLookup(m => m.ChildId);
        var historicalEdges = historical?.Memberships.ToLookup(m => m.ChildId);
        var sizing = structure.SizingPeriods.ToLookup(p => p.TeamId);

        var leftOut = new List<WorkDistributionItem>();
        var placed = new List<PlacedItem>(workItems.Count);
        foreach (var item in workItems)
        {
            // Every placed item must land in a period, and the periods cover only the window.
            if (item.DoneOn < from || item.DoneOn > to)
                continue;

            // By historical relationships, work done while the team sat outside this hierarchy is not this hierarchy's
            // work; by current ones, only a team that is beneath it now counts, whenever the work was done.
            var path = PathToRoot(item.TeamId, item.DoneOn, structure.RootId, parentEdges);
            if (path is null)
            {
                if (historicalEdges is not null && PathToRoot(item.TeamId, item.DoneOn, structure.RootId, historicalEdges) is not null)
                    leftOut.Add(item);
                continue;
            }

            // A team with no operating model on the day is treated as count-sized.
            var sizingMethod = sizing[item.TeamId].FirstOrDefault(p => p.IncludesDate(item.DoneOn))?.SizingMethod ?? SizingMethod.Count;
            var estimate = sizingMethod == SizingMethod.Count
                ? null
                : WorkItemEstimate.Of(sizingMethod, item.StoryPoints, item.Effort, item.Size);
            var project = item.ProjectId is { } projectId && projects.TryGetValue(projectId, out var found) ? found : null;
            var owner = byOwner ? owners!.OwnerOf(item.TeamId, item.DoneOn, options.TeamRelationships) : null;
            placed.Add(new PlacedItem(item, path, sizingMethod, estimate, project, owner));
        }

        Measure(placed, options);

        var buckets = ReportPeriods.Between(from, to);
        var groups = new Dictionary<string, GroupAccumulator>();
        var rows = new Dictionary<Guid, RowAccumulator>();
        var periods = buckets.Select(b => new PeriodAccumulator(b.Start, b.End)).ToList();

        foreach (var p in placed)
        {
            var value = p.Value ?? 0;
            var period = periods.First(b => b.Start <= p.Item.DoneOn && p.Item.DoneOn <= b.End);
            period.Add(p, value);

            foreach (var teamId in p.Path)
                rows.GetOrAdd(teamId, _ => new RowAccumulator()).Add(p, value);

            foreach (var (groupId, weight) in GroupsOf(p, options))
            {
                var group = groups.GetOrAdd(groupId, id => GroupAccumulator.For(id, p, options.Dimension));
                group.Add(p, weight, value);
                period.AddToGroup(groupId, weight * value);
                foreach (var teamId in p.Path)
                    rows[teamId].AddToGroup(groupId, weight * value, weight);
            }
        }

        var total = placed.Sum(p => p.Value ?? 0);
        var orderedGroups = groups.Values
            .OrderBy(g => g.Kind switch { WorkDistributionGroupKind.Record => 0, WorkDistributionGroupKind.MissingLevel => 1, _ => 2 })
            .ThenByDescending(g => g.Value)
            .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var teamRows = TeamRows(structure, teamsById, rows, orderedGroups, options, from, to);

        return new TeamWorkDistributionDto
        {
            Team = team,
            Dimension = options.Dimension,
            TeamRelationships = options.TeamRelationships,
            LeftOut = leftOut.Count == 0 ? null : LeftOut(leftOut, historical!),
            From = from,
            To = to,
            TimeZone = calendar.ZoneOn(to).Id,
            Summary = new WorkDistributionSummaryDto
            {
                ItemsCompleted = placed.Count,
                ItemsInPointSizedTeams = placed.Count(p => p.UsesPoints),
                EstimatedItems = placed.Count(p => p.UsesPoints && p.Estimate is not null),
                StoryPoints = placed.Where(p => p.UsesPoints).Sum(p => p.Estimate ?? 0),
                FilledItems = placed.Count(p => p.Filled is not null),
                FilledStoryPoints = placed.Where(p => p.UsesPoints).Sum(p => p.Filled ?? 0),
                TeamsIncluded = placed.Select(p => p.Item.TeamId).Distinct().Count(),
                ExcludedTeams = [.. teamRows
                    .Where(r => r.Excluded && !r.IsTeamOfTeams)
                    .Select(r => new WorkDistributionTeamReferenceDto(r.TeamId, r.Code, r.Name))],
                NoProjectItems = placed.Count(p => p.Project is null),
                NoProjectShare = Percent(placed.Where(p => p.Project is null).Sum(p => p.Value ?? 0), total),
            },
            Groups = [.. orderedGroups.Select(g => g.ToDto(total, teamsById, options.Dimension))],
            Teams = teamRows,
            Periods = [.. periods.Select(p => p.ToDto(orderedGroups))],
            OwnerChanges = byOwner ? OwnerChanges(placed, from, to, structure.RootId, parentEdges, teamsById, owners!) : [],
        };
    }

    private static WorkDistributionLeftOutDto LeftOut(List<WorkDistributionItem> items, TeamStructure historical)
    {
        var teamIds = items.Select(i => i.TeamId).ToHashSet();

        return new WorkDistributionLeftOutDto(
            items.Count,
            [.. historical.Teams
                .Where(t => teamIds.Contains(t.Id))
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                .Select(t => new WorkDistributionTeamReferenceDto(t.Id, t.Code, t.Name))]);
    }

    /// <summary>
    /// The changes of owner in the range among the teams whose work the report counts, one entry for all the teams that
    /// changed the same way on the same day.
    /// </summary>
    /// <remarks>
    /// Only days a team was active and under the root are compared, since its work on any other day is not in the report: a
    /// team that joins the hierarchy and takes its owner, or that is created with one, has not changed owner here. By
    /// current relationships a team is under the root on every day, so a change it brought with it is named. Days
    /// after today are left out: a planned change has not happened, and no work is done under it yet.
    /// </remarks>
    private static List<WorkDistributionOwnerChangeDto> OwnerChanges(
        List<PlacedItem> placed,
        LocalDate from,
        LocalDate to,
        Guid rootId,
        ILookup<Guid, TeamStructureMembership> parentEdges,
        Dictionary<Guid, TeamStructureTeam> teamsById,
        WorkDistributionOwners owners)
    {
        List<(LocalDate Date, BusinessOrganizationReferenceDto From, BusinessOrganizationReferenceDto To, TeamStructureTeam Team)> changes = [];
        foreach (var teamId in placed.Select(p => p.Item.TeamId).Distinct())
        {
            var team = teamsById[teamId];
            var last = LocalDate.Min(to, owners.Today);
            BusinessOrganizationReferenceDto? previous = null;
            for (var day = from; day <= last; day = day.PlusDays(1))
            {
                if (!team.IsActiveOn(day) || PathToRoot(teamId, day, rootId, parentEdges) is null)
                    continue;

                var owner = owners.OwnerOn(teamId, day);
                if (previous is not null && previous.Id != owner.Id)
                    changes.Add((day, previous, owner, team));
                previous = owner;
            }
        }

        return [.. changes
            .GroupBy(c => (c.Date, FromId: c.From.Id, ToId: c.To.Id))
            .Select(g => new WorkDistributionOwnerChangeDto
            {
                Date = g.Key.Date,
                From = g.First().From,
                To = g.First().To,
                Teams = [.. g
                    .OrderBy(c => c.Team.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(c => new WorkDistributionTeamReferenceDto(c.Team.Id, c.Team.Code, c.Team.Name))],
            })
            .OrderBy(c => c.Date)
            .ThenBy(c => c.From.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.To.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <returns>The team and each parent up to the root on <paramref name="date"/>; null when it was not under the root that day.</returns>
    private static List<Guid>? PathToRoot(Guid teamId, LocalDate date, Guid rootId, ILookup<Guid, TeamStructureMembership> parentEdges)
    {
        var path = new List<Guid> { teamId };
        var current = teamId;
        while (current != rootId)
        {
            var edge = parentEdges[current].FirstOrDefault(e => e.IncludesDate(date));
            if (edge is null || path.Contains(edge.ParentId))
                return null;

            current = edge.ParentId;
            path.Add(current);
        }

        return path;
    }

    private static void Measure(List<PlacedItem> placed, WorkDistributionOptions options)
    {
        var fillByTeamAndType = new Dictionary<(Guid, SizingMethod, string), double>();
        var fillByTeam = new Dictionary<(Guid, SizingMethod), double>();
        if (options.Unestimated == UnestimatedHandling.TeamAverage)
        {
            var estimated = placed.Where(p => p.SizingMethod != SizingMethod.Count && p.Estimate is not null).ToList();
            fillByTeamAndType = estimated
                .GroupBy(p => (p.Item.TeamId, p.SizingMethod, TypeKey(p.Item.WorkTypeName)))
                .ToDictionary(g => g.Key, g => g.Average(p => p.Estimate!.Value));
            fillByTeam = estimated
                .GroupBy(p => (p.Item.TeamId, p.SizingMethod))
                .ToDictionary(g => g.Key, g => g.Average(p => p.Estimate!.Value));
        }

        // The item's estimate in its team's sizing method on the day, or the fill; null under Count.
        double? Estimated(PlacedItem p)
        {
            if (p.SizingMethod == SizingMethod.Count)
                return null;
            if (p.Estimate is { } estimate)
                return estimate;

            // Averages are per team and sizing method because an estimate is relative within a team's own unit,
            // and per work type because bugs and tasks are often left unestimated and a story average would
            // inflate them.
            if (fillByTeamAndType.TryGetValue((p.Item.TeamId, p.SizingMethod, TypeKey(p.Item.WorkTypeName)), out var fill)
                || fillByTeam.TryGetValue((p.Item.TeamId, p.SizingMethod), out fill))
            {
                p.Filled = fill;
                return fill;
            }

            return null;
        }

        switch (options.Measure)
        {
            case WorkDistributionMeasure.Count:
                foreach (var p in placed)
                    p.Value = 1;
                break;

            case WorkDistributionMeasure.StoryPoints:
                foreach (var p in placed)
                    p.Value = p.UsesPoints ? Estimated(p) : null;
                break;

            // A team's split is measured in each sizing method it used in the window, then weighed by that
            // unit's share of completed items: estimates are never added across units, not even one team's
            // before and after it changed how it sizes.
            case WorkDistributionMeasure.TeamEffort:
                foreach (var teamItems in placed.GroupBy(p => (p.Item.TeamId, p.SizingMethod)))
                {
                    var own = teamItems.Select(p => (Item: p, Value: p.SizingMethod == SizingMethod.Count ? 1 : Estimated(p))).ToList();
                    var sum = own.Sum(x => x.Value ?? 0);

                    // A team with nothing estimated in its unit still did the work; its items weigh equally.
                    if (sum <= 0)
                    {
                        own = [.. teamItems.Select(p => (Item: p, Value: (double?)1))];
                        sum = own.Count;
                    }

                    var teamWeight = (double)own.Count / placed.Count * 100;
                    foreach (var (item, value) in own)
                        item.Value = value is null ? null : teamWeight * value.Value / sum;
                }
                break;
        }
    }

    private static IEnumerable<(string GroupId, double Weight)> GroupsOf(PlacedItem p, WorkDistributionOptions options)
    {
        var project = p.Project;
        switch (options.Dimension)
        {
            case WorkDistributionDimension.WorkType:
                yield return ($"type:{TypeKey(p.Item.WorkTypeName)}", 1);
                yield break;

            case WorkDistributionDimension.BusinessOrganization:
                yield return ($"organization:{p.Owner!.Id}", 1);
                yield break;

            case WorkDistributionDimension.Portfolio when project is not null:
                yield return ($"portfolio:{project.Portfolio.Id}", 1);
                yield break;

            case WorkDistributionDimension.Program when project is not null:
                yield return project.Program is null ? (MissingLevelGroupId, 1) : ($"program:{project.Program.Id}", 1);
                yield break;

            case WorkDistributionDimension.Project when project is not null:
                yield return ($"project:{project.ProjectId}", 1);
                yield break;

            case WorkDistributionDimension.StrategicTheme when project is not null:
                if (project.Themes.Count == 0)
                {
                    yield return (MissingLevelGroupId, 1);
                    yield break;
                }

                var weight = options.ThemeCounting == ThemeCounting.SplitEvenly ? 1.0 / project.Themes.Count : 1;
                foreach (var theme in project.Themes)
                    yield return ($"theme:{theme.Id}", weight);
                yield break;

            default:
                yield return (NoProjectGroupId, 1);
                yield break;
        }
    }

    private static List<WorkDistributionTeamRowDto> TeamRows(
        TeamStructure structure,
        Dictionary<Guid, TeamStructureTeam> teamsById,
        Dictionary<Guid, RowAccumulator> rows,
        List<GroupAccumulator> groups,
        WorkDistributionOptions options,
        LocalDate from,
        LocalDate to)
    {
        // A team that moved inside the window is drawn under its latest parent; its work still rolls up to
        // whichever parent it had on the day each item was done.
        var latestParent = structure.Memberships
            .GroupBy(m => m.ChildId)
            .ToDictionary(g => g.Key, g => g.MaxBy(m => m.Start)!.ParentId);
        var children = latestParent
            .Where(x => x.Key != structure.RootId && teamsById.ContainsKey(x.Key))
            .ToLookup(x => x.Value, x => teamsById[x.Key]);

        // By current relationships the structure holds every team that ever closed beneath the root. One with no part in
        // the window is a row only to hold up a team that has.
        var shown = new HashSet<Guid>();
        foreach (var team in structure.Teams.Where(t =>
            options.TeamRelationships == TeamRelationships.Historical || rows.ContainsKey(t.Id) || t.IsActiveWithin(from, to)))
        {
            Guid? id = team.Id;
            while (id is { } next && shown.Add(next))
                id = latestParent.TryGetValue(next, out var parentId) ? parentId : null;
        }

        var result = new List<WorkDistributionTeamRowDto>(teamsById.Count);
        var visited = new HashSet<Guid>();
        var pending = new Stack<(TeamStructureTeam Team, Guid? ParentId, int Level)>();
        if (teamsById.TryGetValue(structure.RootId, out var root))
            pending.Push((root, null, 0));

        while (pending.TryPop(out var next))
        {
            if (!visited.Add(next.Team.Id))
                continue;

            var row = rows.GetValueOrDefault(next.Team.Id) ?? new RowAccumulator();
            var excluded = options.Measure == WorkDistributionMeasure.StoryPoints && row.Items > 0 && row.PointSizedItems == 0;

            result.Add(new WorkDistributionTeamRowDto
            {
                TeamId = next.Team.Id,
                Code = next.Team.Code,
                Name = next.Team.Name,
                IsTeamOfTeams = next.Team.Type == TeamType.TeamOfTeams,
                ParentId = next.ParentId,
                Level = next.Level,
                Excluded = excluded,
                ExcludedReason = excluded ? "Does not size in story points, so its work has none to count." : null,
                Items = row.Items,
                StoryPoints = row.StoryPoints,
                Value = row.Value,
                Cells = [.. groups.Select(g =>
                {
                    var (value, items) = row.ByGroup.GetValueOrDefault(g.Id);
                    return new WorkDistributionCellDto(value, Percent(value, row.Value), items);
                })],
                NoProjectShare = options.Dimension == WorkDistributionDimension.WorkType ? Percent(row.NoProjectValue, row.Value) : null,
            });

            // Pushed in reverse so they pop in name order.
            foreach (var child in children[next.Team.Id].Where(t => shown.Contains(t.Id)).OrderByDescending(t => t.Name, StringComparer.OrdinalIgnoreCase))
                pending.Push((child, next.Team.Id, next.Level + 1));
        }

        return result;
    }

    private static string TypeKey(string workTypeName) => workTypeName.Trim().ToUpperInvariant();

    private static double Percent(double part, double whole) => whole > 0 ? part / whole * 100 : 0;

    private static TValue GetOrAdd<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key, Func<TKey, TValue> create)
        where TKey : notnull
    {
        if (!dictionary.TryGetValue(key, out var value))
        {
            value = create(key);
            dictionary[key] = value;
        }

        return value;
    }

    private sealed class PlacedItem(WorkDistributionItem item, List<Guid> path, SizingMethod sizingMethod, double? estimate, ProjectClassification? project, BusinessOrganizationReferenceDto? owner)
    {
        public WorkDistributionItem Item { get; } = item;

        /// <summary>The item's team, then each parent up to the root, by the relationships asked for.</summary>
        public List<Guid> Path { get; } = path;

        /// <summary>The team's sizing method on the day the item was done.</summary>
        public SizingMethod SizingMethod { get; } = sizingMethod;

        public bool UsesPoints => SizingMethod == SizingMethod.StoryPoints;

        /// <summary>The item's estimate in <see cref="SizingMethod"/>; null when it has none, or under Count.</summary>
        public double? Estimate { get; } = estimate;
        public ProjectClassification? Project { get; } = project;

        /// <summary>The business organization the item is put under; null in every other dimension.</summary>
        public BusinessOrganizationReferenceDto? Owner { get; } = owner;

        /// <summary>
        /// The estimate filled in from the team's average in its sizing method; null when the item was estimated
        /// or not filled.
        /// </summary>
        public double? Filled { get; set; }

        /// <summary>Null when the measure leaves the item out.</summary>
        public double? Value { get; set; }
    }

    private sealed class GroupAccumulator
    {
        private readonly SortedSet<string> _projectKeys = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Guid> _programIds = [];
        private readonly Dictionary<Guid, (double Value, double Items)> _byTeam = [];

        public required string Id { get; init; }
        public required WorkDistributionGroupKind Kind { get; init; }
        public Guid? RecordId { get; init; }
        public string? RecordKey { get; init; }
        public string? RecordCode { get; init; }
        public required string Name { get; init; }
        public PpmRecordReference? Portfolio { get; init; }
        public PpmRecordReference? Program { get; init; }

        public double Items { get; private set; }
        public double StoryPoints { get; private set; }
        public double FilledStoryPoints { get; private set; }
        public double Value { get; private set; }
        public double NoProjectValue { get; private set; }

        public static GroupAccumulator For(string id, PlacedItem first, WorkDistributionDimension dimension)
        {
            if (id == NoProjectGroupId)
                return new GroupAccumulator { Id = id, Kind = WorkDistributionGroupKind.NoProject, Name = "No project" };

            if (id == MissingLevelGroupId)
            {
                var name = dimension == WorkDistributionDimension.Program ? "No program" : "No theme";
                return new GroupAccumulator { Id = id, Kind = WorkDistributionGroupKind.MissingLevel, Name = name };
            }

            var project = first.Project;
            return dimension switch
            {
                WorkDistributionDimension.Portfolio => Record(id, project!.Portfolio),
                WorkDistributionDimension.Program => Record(id, project!.Program!, project.Portfolio),
                WorkDistributionDimension.Project => new GroupAccumulator
                {
                    Id = id,
                    Kind = WorkDistributionGroupKind.Record,
                    RecordId = project!.ProjectId,
                    RecordKey = project.ProjectKey,
                    Name = project.ProjectName,
                    Portfolio = project.Portfolio,
                    Program = project.Program,
                },
                WorkDistributionDimension.StrategicTheme => Record(id, project!.Themes.Single(t => id == $"theme:{t.Id}")),
                WorkDistributionDimension.BusinessOrganization => new GroupAccumulator
                {
                    Id = id,
                    Kind = WorkDistributionGroupKind.Record,
                    RecordId = first.Owner!.Id,
                    RecordKey = first.Owner.Key.ToString(),
                    RecordCode = first.Owner.Code,
                    Name = first.Owner.Name,
                },
                _ => new GroupAccumulator { Id = id, Kind = WorkDistributionGroupKind.Record, Name = first.Item.WorkTypeName.Trim() },
            };
        }

        private static GroupAccumulator Record(string id, PpmRecordReference record, PpmRecordReference? portfolio = null) => new()
        {
            Id = id,
            Kind = WorkDistributionGroupKind.Record,
            RecordId = record.Id,
            RecordKey = record.Key.ToString(),
            Name = record.Name,
            Portfolio = portfolio,
        };

        public void Add(PlacedItem p, double weight, double value)
        {
            Items += weight;
            if (p.UsesPoints && p.Estimate is { } estimate)
                StoryPoints += weight * estimate;
            if (p.UsesPoints && p.Filled is { } filled)
                FilledStoryPoints += weight * filled;
            Value += weight * value;
            if (p.Project is null)
                NoProjectValue += weight * value;

            if (p.Project is not null)
            {
                _projectKeys.Add(p.Project.ProjectKey);
                if (p.Project.Program is not null)
                    _programIds.Add(p.Project.Program.Id);
            }

            var (teamValue, teamItems) = _byTeam.GetValueOrDefault(p.Item.TeamId);
            _byTeam[p.Item.TeamId] = (teamValue + weight * value, teamItems + weight);
        }

        public WorkDistributionGroupDto ToDto(double total, Dictionary<Guid, TeamStructureTeam> teamsById, WorkDistributionDimension dimension)
        {
            var largest = _byTeam
                .Where(x => teamsById.ContainsKey(x.Key))
                .OrderByDescending(x => x.Value.Value)
                .ThenByDescending(x => x.Value.Items)
                .Select(x => (KeyValuePair<Guid, (double Value, double Items)>?)x)
                .FirstOrDefault();

            return new WorkDistributionGroupDto
            {
                Id = Id,
                Kind = Kind,
                RecordId = RecordId,
                RecordKey = RecordKey,
                RecordCode = RecordCode,
                Name = Name,
                Portfolio = Portfolio is null ? null : NavigationDto.Create(Portfolio.Id, Portfolio.Key, Portfolio.Name),
                Program = Program is null ? null : NavigationDto.Create(Program.Id, Program.Key, Program.Name),
                ProjectKeys = [.. _projectKeys],
                ProgramCount = _programIds.Count,
                Items = Items,
                StoryPoints = StoryPoints,
                FilledStoryPoints = FilledStoryPoints,
                Value = Value,
                Share = Percent(Value, total),
                NoProjectValue = dimension == WorkDistributionDimension.WorkType ? NoProjectValue : null,
                NoProjectShare = dimension == WorkDistributionDimension.WorkType ? Percent(NoProjectValue, Value) : null,
                LargestContributor = largest is { } l
                    ? new WorkDistributionContributorDto(l.Key, teamsById[l.Key].Code, teamsById[l.Key].Name, l.Value.Value, l.Value.Items)
                    : null,
            };
        }
    }

    private sealed class RowAccumulator
    {
        public int Items { get; private set; }
        public int PointSizedItems { get; private set; }
        public double StoryPoints { get; private set; }
        public double Value { get; private set; }
        public double NoProjectValue { get; private set; }
        public Dictionary<string, (double Value, double Items)> ByGroup { get; } = [];

        public void Add(PlacedItem p, double value)
        {
            Items++;
            if (p.UsesPoints)
            {
                PointSizedItems++;
                StoryPoints += p.Estimate ?? 0;
            }

            Value += value;
            if (p.Project is null)
                NoProjectValue += value;
        }

        public void AddToGroup(string groupId, double value, double items)
        {
            var (currentValue, currentItems) = ByGroup.GetValueOrDefault(groupId);
            ByGroup[groupId] = (currentValue + value, currentItems + items);
        }
    }

    private sealed class PeriodAccumulator(LocalDate start, LocalDate end)
    {
        private readonly Dictionary<string, double> _byGroup = [];

        public LocalDate Start { get; } = start;
        public LocalDate End { get; } = end;
        public int Items { get; private set; }
        public double Value { get; private set; }
        public double NoProjectValue { get; private set; }

        public void Add(PlacedItem p, double value)
        {
            Items++;
            Value += value;
            if (p.Project is null)
                NoProjectValue += value;
        }

        public void AddToGroup(string groupId, double value) =>
            _byGroup[groupId] = _byGroup.GetValueOrDefault(groupId) + value;

        public WorkDistributionPeriodDto ToDto(List<GroupAccumulator> groups) => new()
        {
            Start = Start,
            End = End,
            Items = Items,
            Value = Value,
            Values = [.. groups.Select(g => _byGroup.GetValueOrDefault(g.Id))],
            Shares = [.. groups.Select(g => Percent(_byGroup.GetValueOrDefault(g.Id), Value))],
            NoProjectShare = Percent(NoProjectValue, Value),
        };
    }
}
