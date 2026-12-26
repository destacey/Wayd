using FluentValidation;
using Wayd.Common.Domain.Authorization;

namespace Wayd.Web.Api.Models.UserManagement.Elevation;

/// <summary>Adds areas to the admin access the current user has on.</summary>
public sealed record AddElevationAreasRequest
{
    /// <summary>The areas to add; at least one, each among the user's available areas.</summary>
    public List<ElevationArea> Areas { get; set; } = [];
}

public sealed class AddElevationAreasRequestValidator : CustomValidator<AddElevationAreasRequest>
{
    public AddElevationAreasRequestValidator()
    {
        RuleFor(r => r.Areas).NotEmpty();
        RuleForEach(r => r.Areas).IsInEnum();
    }
}
