using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Planning.Application.Roadmaps;
using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Search;

/// <summary>
/// Searches planning intervals, their iterations, teams and objectives, sprints and roadmaps for global search,
/// each only for a caller who may view it.
/// </summary>
public sealed class SearchPlanningForGlobalSearchQueryHandler(IPlanningDbContext planningDbContext, ISystemCalendar systemCalendar, ICurrentPrincipal currentPrincipal)
    : IQueryHandler<SearchPlanningForGlobalSearchQuery, ServiceSearchResponse>
{
    private readonly IPlanningDbContext _planningDbContext = planningDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <summary>Returns a category for each kind of record the caller may view.</summary>
    /// <remarks>
    /// A planning interval's iterations and teams are read through the planning interval's own endpoints, so the
    /// Planning Intervals permission covers all three.
    /// </remarks>
    public async Task<ServiceSearchResponse> Handle(SearchPlanningForGlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Request.SearchTerm;
        var max = request.Request.MaxResultsPerCategory;
        var categories = new List<GlobalSearchCategoryDto>();

        var canViewPlanningIntervals = await _currentPrincipal.CanSearch(ApplicationResource.PlanningIntervals, cancellationToken);

        if (canViewPlanningIntervals)
        {
            categories.Add(await SearchPlanningIntervals(term, max, cancellationToken));
            categories.Add(await SearchPlanningIntervalIterations(term, max, cancellationToken));
        }

        if (await _currentPrincipal.CanSearch(ApplicationResource.Iterations, cancellationToken))
            categories.Add(await SearchSprints(term, max, cancellationToken));

        if (canViewPlanningIntervals)
            categories.Add(await SearchPlanningIntervalTeams(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.Roadmaps, cancellationToken))
            categories.Add(await SearchRoadmaps(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.PlanningIntervalObjectives, cancellationToken))
            categories.Add(await SearchObjectives(term, max, cancellationToken));

        return new ServiceSearchResponse { Categories = categories };
    }

    private async Task<GlobalSearchCategoryDto> SearchPlanningIntervals(string term, int max, CancellationToken cancellationToken)
    {
        var piQuery = _planningDbContext.PlanningIntervals
            .Where(pi => pi.Name.Contains(term));

        var piCount = await piQuery.CountAsync(cancellationToken);
        var pis = await piQuery
            .OrderBy(pi => pi.Name)
            .Select(pi => new GlobalSearchResultItemDto
            {
                Title = pi.Name,
                Subtitle = null,
                Key = pi.Key.ToString(),
                EntityType = nameof(PlanningInterval)
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Planning Intervals",
            Slug = "planning-intervals",
            Items = pis,
            TotalCount = piCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchPlanningIntervalIterations(string term, int max, CancellationToken cancellationToken)
    {
        var iterationQuery = _planningDbContext.PlanningIntervals
            .SelectMany(pi => pi.Iterations, (pi, iter) => new { pi, iter })
            .Where(x => x.iter.Name.Contains(term));

        var iterationCount = await iterationQuery.CountAsync(cancellationToken);
        var iterations = await iterationQuery
            .OrderBy(x => x.pi.Name)
            .ThenBy(x => x.iter.Name)
            .Select(x => new GlobalSearchResultItemDto
            {
                Title = x.iter.Name,
                Subtitle = x.pi.Name,
                Key = x.iter.Key.ToString(),
                EntityType = nameof(PlanningIntervalIteration),
                AuxKey = x.pi.Key.ToString()
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "PI Iterations",
            Slug = "pi-iterations",
            Items = iterations,
            TotalCount = iterationCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchSprints(string term, int max, CancellationToken cancellationToken)
    {
        var sprintQuery = _planningDbContext.PlanningSprints
            .Where(i => i.Type == IterationType.Sprint && i.Name.Contains(term));

        var sprintCount = await sprintQuery.CountAsync(cancellationToken);
        var sprints = await sprintQuery
            .OrderBy(i => i.Name)
            .Select(i => new GlobalSearchResultItemDto
            {
                Title = i.Name,
                Subtitle = i.Team != null ? i.Team.Name : null,
                Key = i.Key.ToString(),
                // The client routes a result on this value, and sprints have always reported it.
                EntityType = "Iteration"
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Sprints",
            Slug = "sprints",
            Items = sprints,
            TotalCount = sprintCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchPlanningIntervalTeams(string term, int max, CancellationToken cancellationToken)
    {
        var piTeamQuery = _planningDbContext.PlanningIntervals
            .SelectMany(pi => pi.Teams, (pi, pit) => new { pi, pit.Team })
            .Where(x => x.Team.Name.Contains(term) || ((string)x.Team.Code).Contains(term));

        var today = await _systemCalendar.Today(cancellationToken);

        var piTeamCount = await piTeamQuery.CountAsync(cancellationToken);
        var piTeams = await piTeamQuery
            .OrderBy(x => x.pi.DateRange.End < today ? 1      // Past
                        : x.pi.DateRange.Start > today ? 2    // Future
                        : 0)                                   // Active
            .ThenByDescending(x => x.pi.DateRange.Start)
            .Select(x => new GlobalSearchResultItemDto
            {
                Title = x.Team.Name,
                Subtitle = x.pi.Name + " - Plan Review",
                Key = ((string)x.Team.Code),
                EntityType = "PiTeam",
                AuxKey = x.pi.Key.ToString() + "|" + ((string)x.Team.Code).ToLower()
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "PI Teams",
            Slug = "pi-teams",
            Items = piTeams,
            TotalCount = piTeamCount
        };
    }

    /// <summary>The roadmaps the caller can see: public ones, those they own, and all of them for a Roadmaps administrator.</summary>
    private async Task<GlobalSearchCategoryDto> SearchRoadmaps(string term, int max, CancellationToken cancellationToken)
    {
        var roadmapReader = await _currentPrincipal.ResolveRoadmapReader(cancellationToken);
        var roadmapQuery = _planningDbContext.Roadmaps
            .Where(roadmapReader.Filter)
            .Where(r => r.Name.Contains(term));

        var roadmapCount = await roadmapQuery.CountAsync(cancellationToken);
        var roadmaps = await roadmapQuery
            .OrderBy(r => r.Name)
            .Select(r => new GlobalSearchResultItemDto
            {
                Title = r.Name,
                Subtitle = null,
                Key = r.Key.ToString(),
                EntityType = nameof(Roadmap)
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Roadmaps",
            Slug = "roadmaps",
            Items = roadmaps,
            TotalCount = roadmapCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchObjectives(string term, int max, CancellationToken cancellationToken)
    {
        var objectiveQuery = _planningDbContext.PlanningIntervals
            .SelectMany(pi => pi.Objectives, (pi, o) => new { pi, o })
            .Where(x => x.o.Name.Contains(term));

        var objectiveCount = await objectiveQuery.CountAsync(cancellationToken);
        var objectives = await objectiveQuery
            .OrderBy(x => x.o.Name)
            .Select(x => new GlobalSearchResultItemDto
            {
                Title = x.o.Name,
                Subtitle = x.o.Team.Name,
                Key = x.o.Key.ToString(),
                EntityType = nameof(PlanningIntervalObjective),
                AuxKey = x.pi.Key.ToString()
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "PI Objectives",
            Slug = "pi-objectives",
            Items = objectives,
            TotalCount = objectiveCount
        };
    }
}
