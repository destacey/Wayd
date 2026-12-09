using Wayd.Common.Domain.Enums;

namespace Wayd.Web.Api.Models.Ppm.Projects;

/// <summary>Logs a new health check on a project; it becomes the current check and expires the previous one.</summary>
public sealed record CreateProjectHealthCheckRequest
{
    /// <summary>The project's assessed health: Healthy, AtRisk or Unhealthy.</summary>
    public HealthStatus Status { get; set; }

    /// <summary>When the check expires and stops being the project's current health; an instant that must be in the future.</summary>
    public Instant Expiration { get; set; }

    /// <summary>What the assessment is based on; at most 1024 characters.</summary>
    public string? Note { get; set; }
}

public sealed class CreateProjectHealthCheckRequestValidator
    : CustomValidator<CreateProjectHealthCheckRequest>
{
    public CreateProjectHealthCheckRequestValidator()
    {
        RuleFor(r => r.Status)
            .IsInEnum()
            .WithMessage("A valid health status must be selected.");

        RuleFor(r => r.Expiration)
            .NotEmpty();

        RuleFor(r => r.Note)
            .MaximumLength(1024);
    }
}
