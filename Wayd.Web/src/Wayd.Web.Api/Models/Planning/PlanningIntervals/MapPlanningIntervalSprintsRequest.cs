using Wayd.Planning.Application.PlanningIntervals.Commands;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// Request model for mapping team sprints to Planning Interval iterations.
/// </summary>
public sealed record MapPlanningIntervalSprintsRequest
{
    /// <summary>
    /// The ID of the planning interval.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The ID of the team whose sprints are being synchronized.
    /// </summary>
    public Guid TeamId { get; set; }

    /// <summary>
    /// The team's complete set of mappings, keyed by iteration id with the sprint id as the value. It replaces the
    /// team's current mappings: a null value, or an iteration left out, leaves that iteration with no sprint for
    /// the team.
    /// </summary>
    public Dictionary<Guid, Guid?> IterationSprintMappings { get; set; } = [];

    public MapPlanningIntervalSprintsCommand ToMapPlanningIntervalSprintsCommand()
    {
        return new MapPlanningIntervalSprintsCommand(Id, TeamId, IterationSprintMappings);
    }
}

public sealed class MapPlanningIntervalSprintsRequestValidator : CustomValidator<MapPlanningIntervalSprintsRequest>
{
    public MapPlanningIntervalSprintsRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Id)
            .NotEmpty()
            .WithMessage("Planning Interval ID is required.");

        RuleFor(r => r.TeamId)
            .NotEmpty()
            .WithMessage("Team ID is required.");

        RuleFor(r => r.IterationSprintMappings)
            .NotNull()
            .WithMessage("Iteration sprint mappings are required.");
    }
}

