using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Enums;
using Wayd.Planning.Application.PlanningIntervals.HealthChecks.Commands;

namespace Wayd.Web.Api.Models.Planning.HealthChecks;

/// <summary>
/// The full replacement values for an objective health check that has not yet expired. Every field is set from
/// the body, so an omitted <c>note</c> is cleared.
/// </summary>
public class UpdatePlanningIntervalObjectiveHealthCheckRequest
{
    /// <summary>The objective's id; required and must match the objective id in the path.</summary>
    public Guid PlanningIntervalObjectiveId { get; set; }

    /// <summary>The health check's id; required and must match the health check id in the path.</summary>
    public Guid Id { get; set; }

    /// <summary>The objective's health: 1 Healthy, 2 AtRisk, 3 Unhealthy.</summary>
    public int StatusId { get; set; }

    /// <summary>When the check expires; required and must be in the future.</summary>
    public Instant Expiration { get; set; }

    /// <summary>Note explaining the status, at most 1024 characters; null or omitted clears it.</summary>
    public string? Note { get; set; }

    public UpdatePlanningIntervalObjectiveHealthCheckCommand ToCommand(Guid planningIntervalId)
        => new(planningIntervalId, PlanningIntervalObjectiveId, Id, (HealthStatus)StatusId, Expiration, Note);
}

public sealed class UpdatePlanningIntervalObjectiveHealthCheckRequestValidator
    : CustomValidator<UpdatePlanningIntervalObjectiveHealthCheckRequest>
{
    public UpdatePlanningIntervalObjectiveHealthCheckRequestValidator(IDateTimeProvider dateTimeProvider)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.PlanningIntervalObjectiveId)
            .NotEmpty();

        RuleFor(r => r.Id)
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
