using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Enums;
using Wayd.Planning.Application.PlanningIntervals.HealthChecks.Commands;

namespace Wayd.Web.Api.Models.Planning.HealthChecks;

/// <summary>
/// A new health check to log on a planning interval objective. Logging one expires the objective's currently
/// active check.
/// </summary>
public class CreatePlanningIntervalObjectiveHealthCheckRequest
{
    /// <summary>The objective's id; required and must match the objective id in the path.</summary>
    public Guid PlanningIntervalObjectiveId { get; set; }

    /// <summary>The objective's health: 1 Healthy, 2 AtRisk, 3 Unhealthy.</summary>
    public int StatusId { get; set; }

    /// <summary>When the check expires; required and must be in the future.</summary>
    public Instant Expiration { get; set; }

    /// <summary>Optional note explaining the status, at most 1024 characters.</summary>
    public string? Note { get; set; }

    public CreatePlanningIntervalObjectiveHealthCheckCommand ToCommand(Guid planningIntervalId)
        => new(planningIntervalId, PlanningIntervalObjectiveId, (HealthStatus)StatusId, Expiration, Note);
}

public sealed class CreatePlanningIntervalObjectiveHealthCheckRequestValidator
    : CustomValidator<CreatePlanningIntervalObjectiveHealthCheckRequest>
{
    public CreatePlanningIntervalObjectiveHealthCheckRequestValidator(IDateTimeProvider dateTimeProvider)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.PlanningIntervalObjectiveId)
            .NotEmpty();

        RuleFor(r => (HealthStatus)r.StatusId)
            .IsInEnum()
            .WithMessage("A valid health status must be selected.");

        RuleFor(r => r.Expiration)
            .NotEmpty()
            .GreaterThan(dateTimeProvider.Now)
            .WithMessage("The Expiration must be in the future.");

        RuleFor(r => r.Note)
            .MaximumLength(1024);
    }
}
