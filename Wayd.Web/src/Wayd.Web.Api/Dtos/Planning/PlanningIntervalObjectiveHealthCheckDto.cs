using Wayd.Common.Application.Dtos;
using Wayd.Planning.Application.Models;
using Wayd.Planning.Application.PlanningIntervals.Dtos;

namespace Wayd.Web.Api.Dtos.Planning;

/// <summary>A planning interval objective with its current health check, one row of the objectives health report.</summary>
public sealed record PlanningIntervalObjectiveHealthCheckDto
{
    /// <summary>The objective's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The objective's key.</summary>
    public int Key { get; set; }

    /// <summary>The objective's name.</summary>
    public required string Name { get; set; }

    /// <summary>The objective's status.</summary>
    public required SimpleNavigationDto Status { get; set; }

    /// <summary>The objective's type.</summary>
    public required SimpleNavigationDto Type { get; set; }

    /// <summary>The planning interval the objective belongs to.</summary>
    public required NavigationDto PlanningInterval { get; set; }

    /// <summary>The team that owns the objective.</summary>
    public required PlanningTeamNavigationDto Team { get; set; }

    /// <summary>The objective's progress percentage.</summary>
    public double Progress { get; set; }

    /// <summary>Whether the objective is a stretch objective rather than a committed one.</summary>
    public bool IsStretch { get; set; }

    /// <summary>The current health check's id; null when the objective has no current health check.</summary>
    public Guid? HealthCheckId { get; set; }

    /// <summary>The current health check's status; null when there is none.</summary>
    public SimpleNavigationDto? HealthStatus { get; set; }

    /// <summary>When the current health check was reported; null when there is none.</summary>
    public Instant? ReportedOn { get; set; }

    /// <summary>When the current health check expires; null when there is none.</summary>
    public Instant? Expiration { get; set; }

    /// <summary>The current health check's note; null when there is none or it has no note.</summary>
    public string? Note { get; set; }

    public static PlanningIntervalObjectiveHealthCheckDto Create(PlanningIntervalObjectiveListDto objective)
    {
        return new PlanningIntervalObjectiveHealthCheckDto()
        {
            Id = objective.Id,
            Key = objective.Key,
            Name = objective.Name,
            Status = objective.Status,
            Type = objective.Type,
            PlanningInterval = objective.PlanningInterval,
            Team = objective.Team,
            Progress = objective.Progress,
            IsStretch = objective.IsStretch,
            HealthCheckId = objective.HealthCheck?.Id,
            HealthStatus = objective.HealthCheck?.Status,
            ReportedOn = objective.HealthCheck?.ReportedOn,
            Expiration = objective.HealthCheck?.Expiration,
            Note = objective.HealthCheck?.Note
        };
    }
}
