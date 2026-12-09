using System.Linq.Expressions;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Planning.Application.Models;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Planning.Application.PlanningIntervals.Queries;

public sealed record GetPlanningIntervalPredictabilityQuery : IQuery<PlanningIntervalPredictabilityDto?>
{
    public GetPlanningIntervalPredictabilityQuery(IdOrKey idOrKey)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<PlanningInterval>();
    }

    public Expression<Func<PlanningInterval, bool>> IdOrKeyFilter { get; }
}

public sealed class GetPlanningIntervalPredictabilityQueryHandler : IQueryHandler<GetPlanningIntervalPredictabilityQuery, PlanningIntervalPredictabilityDto?>
{
    private readonly IPlanningDbContext _planningDbContext;
    private readonly ILogger<GetPlanningIntervalPredictabilityQueryHandler> _logger;
    private readonly ISystemCalendar _systemCalendar;

    public GetPlanningIntervalPredictabilityQueryHandler(IPlanningDbContext planningDbContext, ILogger<GetPlanningIntervalPredictabilityQueryHandler> logger, ISystemCalendar systemCalendar)
    {
        _planningDbContext = planningDbContext;
        _logger = logger;
        _systemCalendar = systemCalendar;
    }

    public async Task<PlanningIntervalPredictabilityDto?> Handle(GetPlanningIntervalPredictabilityQuery request, CancellationToken cancellationToken)
    {
        var planningInterval = await _planningDbContext.PlanningIntervals
            .Include(p => p.Teams.Where(t => t.Team.Type == TeamType.Team))
                .ThenInclude(t => t.Team)
            .Include(p => p.Objectives.Where(o => o.Type == PlanningIntervalObjectiveType.Team))
            .AsNoTracking()
            .FirstOrDefaultAsync(request.IdOrKeyFilter, cancellationToken);

        if (planningInterval is null)
            return null;
        else if (!planningInterval.Teams.Any())
            return new PlanningIntervalPredictabilityDto(null, []);

        var currentDate = await _systemCalendar.Today(cancellationToken);

        // Grouped once for each team's regular, stretch and completed objective counts.
        var objectivesByTeam = planningInterval.Objectives
            .GroupBy(o => o.TeamId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var teamPredictabilities = planningInterval.Teams
            .Select(t =>
            {
                objectivesByTeam.TryGetValue(t.TeamId, out var teamObjectives);
                teamObjectives ??= [];
                return new PlanningIntervalTeamPredictabilityDto
                {
                    Team = PlanningTeamNavigationDto.FromPlanningTeam(t.Team),
                    Predictability = planningInterval.CalculatePredictability(currentDate, t.TeamId),
                    RegularObjectivesCount = teamObjectives.Count(o => !o.IsStretch),
                    StretchObjectivesCount = teamObjectives.Count(o => o.IsStretch),
                    CompletedObjectivesCount = teamObjectives.Count(o => o.Status == ObjectiveStatus.Completed),
                };
            })
            .OrderBy(t => t.Team.Name)
            .ToList();

        return new PlanningIntervalPredictabilityDto(planningInterval.CalculatePredictability(currentDate), teamPredictabilities);
    }
}

/// <summary>How predictably a planning interval's teams are delivering their committed team objectives, overall and team by team, as of today.</summary>
/// <param name="Predictability">
/// The share of the planning interval's committed (non-stretch) team objectives that are completed, as a percentage
/// from 0 to 100 with two decimals; completed stretch objectives also count, capped at 100. Null when the planning
/// interval has not started, has no team objectives, or has no teams.
/// </param>
/// <param name="TeamPredictabilities">Each team in the planning interval (teams of teams are left out), ordered by name.</param>
public sealed record PlanningIntervalPredictabilityDto(double? Predictability, List<PlanningIntervalTeamPredictabilityDto> TeamPredictabilities);

/// <summary>One team's predictability in a planning interval.</summary>
public sealed record PlanningIntervalTeamPredictabilityDto
{
    /// <summary>The team the predictability is for.</summary>
    public required PlanningTeamNavigationDto Team { get; init; }
    /// <summary>
    /// The share of the team's committed (non-stretch) objectives that are completed, as a percentage from 0 to 100
    /// with two decimals; completed stretch objectives also count, capped at 100. Null when the planning interval has
    /// not started or the team has no objectives; 0 when all of them are stretch objectives.
    /// </summary>
    public double? Predictability { get; init; }

    /// <summary>Count of non-stretch (committed) objectives for this team.</summary>
    public int RegularObjectivesCount { get; init; }
    /// <summary>Count of the team's stretch objectives.</summary>
    public int StretchObjectivesCount { get; init; }
    /// <summary>Count of the team's objectives in the Completed status, stretch objectives included.</summary>
    public int CompletedObjectivesCount { get; init; }
}
