using Wayd.Planning.Application.PlanningIntervals.Commands;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// New name, description and objectives lock for a planning interval. Its dates and iterations are set
/// separately.
/// </summary>
public sealed record UpdatePlanningIntervalRequest
{
    /// <summary>The planning interval's id, matching the one in the path.</summary>
    public Guid Id { get; set; }

    /// <summary>The planning interval's name.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the planning interval is for.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the interval's objectives are locked against changes.</summary>
    public bool ObjectivesLocked { get; set; }

    public UpdatePlanningIntervalCommand ToUpdatePlanningIntervalCommand()
    {
        return new UpdatePlanningIntervalCommand(Id, Name, Description, ObjectivesLocked);
    }
}

public sealed class UpdatePlanningIntervalRequestValidator : CustomValidator<UpdatePlanningIntervalRequest>
{
    public UpdatePlanningIntervalRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Description)
            .MaximumLength(2048);
    }
}
