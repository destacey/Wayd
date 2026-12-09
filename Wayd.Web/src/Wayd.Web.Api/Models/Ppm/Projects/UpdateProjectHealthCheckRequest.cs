using Wayd.Common.Domain.Enums;

namespace Wayd.Web.Api.Models.Ppm.Projects;

/// <summary>Corrects what an unexpired health check reported; every field is overwritten. To report a new assessment, log a new check instead.</summary>
public sealed record UpdateProjectHealthCheckRequest
{
    /// <summary>The project's assessed health: Healthy, AtRisk or Unhealthy.</summary>
    public HealthStatus Status { get; set; }

    /// <summary>When the check expires and stops being the project's current health; an instant that must be in the future.</summary>
    public Instant Expiration { get; set; }

    /// <summary>What the assessment is based on; at most 1024 characters. Omitting it clears the note.</summary>
    public string? Note { get; set; }
}

public sealed class UpdateProjectHealthCheckRequestValidator
    : CustomValidator<UpdateProjectHealthCheckRequest>
{
    public UpdateProjectHealthCheckRequestValidator()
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
