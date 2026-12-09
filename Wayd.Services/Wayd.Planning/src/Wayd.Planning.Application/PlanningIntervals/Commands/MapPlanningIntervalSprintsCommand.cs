namespace Wayd.Planning.Application.PlanningIntervals.Commands;

/// <summary>
/// Replaces a team's sprint mappings in a Planning Interval with the complete desired state.
/// </summary>
/// <param name="PlanningIntervalId">The Planning Interval ID.</param>
/// <param name="TeamId">The team whose sprints are being synchronized.</param>
/// <param name="IterationSprintMappings">
/// Sprint id by iteration id. A sprint id maps that sprint to the iteration; null unmaps the team's sprint from it.
/// Every sprint of the team not named here is unmapped, including one in an iteration left out.
/// </param>
public sealed record MapPlanningIntervalSprintsCommand(
    Guid PlanningIntervalId,
    Guid TeamId,
    Dictionary<Guid, Guid?> IterationSprintMappings) : ICommand;

public sealed class MapPlanningIntervalSprintsCommandValidator : CustomValidator<MapPlanningIntervalSprintsCommand>
{
    private readonly IPlanningDbContext _planningDbContext;

    public MapPlanningIntervalSprintsCommandValidator(IPlanningDbContext planningDbContext)
    {
        _planningDbContext = planningDbContext;

        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.PlanningIntervalId)
            .NotEmpty()
            .WithMessage("Planning Interval ID is required.");

        RuleFor(c => c.TeamId)
            .NotEmpty()
            .WithMessage("Team ID is required.");

        RuleFor(c => c.IterationSprintMappings)
            .NotNull()
            .WithMessage("Iteration sprint mappings are required.");

        RuleFor(c => c)
            .MustAsync(async (command, cancellationToken) => await TeamBelongsToPlanningInterval(command.PlanningIntervalId, command.TeamId, cancellationToken))
            .WithMessage("The team must be part of the Planning Interval.");

        RuleFor(c => c)
            .MustAsync(async (command, cancellationToken) => await IterationsBelongToPlanningInterval(command.PlanningIntervalId, command.IterationSprintMappings.Keys, cancellationToken))
            .WithMessage("All iterations must belong to the Planning Interval.");
    }

    private async Task<bool> TeamBelongsToPlanningInterval(Guid planningIntervalId, Guid teamId, CancellationToken cancellationToken)
    {
        return await _planningDbContext.PlanningIntervals
            .Where(pi => pi.Id == planningIntervalId)
            .SelectMany(pi => pi.Teams)
            .AnyAsync(t => t.TeamId == teamId, cancellationToken);
    }

    private async Task<bool> IterationsBelongToPlanningInterval(Guid planningIntervalId, IEnumerable<Guid> iterationIds, CancellationToken cancellationToken)
    {
        var piIterationIds = await _planningDbContext.PlanningIntervals
            .Where(pi => pi.Id == planningIntervalId)
            .SelectMany(pi => pi.Iterations)
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);

        return iterationIds.All(id => piIterationIds.Contains(id));
    }
}

public sealed class MapPlanningIntervalSprintsCommandHandler(
IPlanningDbContext planningDbContext,
ICurrentUser currentUser,
IDateTimeProvider dateTimeProvider,
ILogger<MapPlanningIntervalSprintsCommandHandler> logger) : ICommandHandler<MapPlanningIntervalSprintsCommand>
{
    private readonly IPlanningDbContext _planningDbContext = planningDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<MapPlanningIntervalSprintsCommandHandler> _logger = logger;

    public async Task<Result> Handle(MapPlanningIntervalSprintsCommand request, CancellationToken cancellationToken)
    {
        var planningInterval = await _planningDbContext.PlanningIntervals
            .Include(pi => pi.Teams)
            .Include(pi => pi.Iterations)
            .Include(pi => pi.IterationSprints)
                .ThenInclude(its => its.Sprint)
            .SingleOrDefaultAsync(pi => pi.Id == request.PlanningIntervalId, cancellationToken);

        if (planningInterval is null)
        {
            _logger.LogWarning("Planning Interval {PlanningIntervalId} not found.", request.PlanningIntervalId);
            return Result.Failure($"Planning Interval {request.PlanningIntervalId} not found.");
        }

        if (!planningInterval.Teams.Any(t => t.TeamId == request.TeamId))
        {
            _logger.LogWarning("Team {TeamId} is not part of Planning Interval {PlanningIntervalId}.",
                request.TeamId, request.PlanningIntervalId);
            return Result.Failure($"Team {request.TeamId} is not part of Planning Interval {request.PlanningIntervalId}.");
        }

        var sprintIds = request.IterationSprintMappings.Values
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var sprints = await _planningDbContext.PlanningSprints
            .Where(i => sprintIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i, cancellationToken);

        // A sprint is mapped in one planning interval at most, a unique index the aggregate cannot see past its own
        // mappings, so one mapped elsewhere is refused here rather than at the database.
        var mappedElsewhere = await _planningDbContext.PlanningIntervalIterationSprints
            .Where(m => sprintIds.Contains(m.SprintId) && m.PlanningIntervalId != request.PlanningIntervalId)
            .Select(m => (Guid?)m.SprintId)
            .FirstOrDefaultAsync(cancellationToken);
        if (mappedElsewhere is { } sprintId)
        {
            var name = sprints.TryGetValue(sprintId, out var sprint) ? sprint.Name : sprintId.ToString();
            return Result.Failure($"Sprint {name} is already mapped in another Planning Interval.");
        }

        var syncResult = planningInterval.SyncTeamSprintMappings(
            request.TeamId,
            request.IterationSprintMappings,
            sprints,
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now);

        if (syncResult.IsFailure)
        {
            _logger.LogWarning("Failed to sync sprints for team {TeamId} in Planning Interval {PlanningIntervalId}: {Error}",
                request.TeamId, request.PlanningIntervalId, syncResult.Error);
            return syncResult;
        }

        await _planningDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Successfully synced sprints for team {TeamId} in Planning Interval {PlanningIntervalId}.",
            request.TeamId, request.PlanningIntervalId);

        return Result.Success();
    }
}
