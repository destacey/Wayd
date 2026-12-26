using FluentValidation;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Domain.Authorization;

namespace Wayd.Web.Api.Models.UserManagement.Elevation;

/// <summary>Turns on admin access for the current user.</summary>
public sealed record StartElevationRequest
{
    /// <summary>The areas to elevate; at least one, each among the user's available areas.</summary>
    public List<ElevationArea> Areas { get; set; } = [];

    /// <summary>Why the access is needed. Recorded in the user's activity.</summary>
    public string Reason { get; set; } = null!;

    /// <summary>How long the access lasts.</summary>
    public ElevationDuration Duration { get; set; }

    public StartElevationCommand ToStartElevationCommand() => new(Areas, Reason, Duration);
}

public sealed class StartElevationRequestValidator : CustomValidator<StartElevationRequest>
{
    public StartElevationRequestValidator()
    {
        RuleFor(r => r.Areas).NotEmpty();
        RuleForEach(r => r.Areas).IsInEnum();
        RuleFor(r => r.Reason).NotEmpty().MaximumLength(StartElevationCommand.MaxReasonLength);
        RuleFor(r => r.Duration).IsInEnum();
    }
}
