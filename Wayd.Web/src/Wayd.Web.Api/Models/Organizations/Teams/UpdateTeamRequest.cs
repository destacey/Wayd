using Wayd.Common.Domain.Extensions.Organizations;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Application.Teams.Commands;

namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>Replaces a team's name, code and description; an omitted description is cleared.</summary>
public sealed record UpdateTeamRequest
{
    /// <summary>The team's id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>The team's name. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The team's short code: 2-10 uppercase letters and digits.</summary>
    public string Code { get; set; } = default!;

    /// <summary>What the team does; at most 1024 characters.</summary>
    public string? Description { get; set; }

    public UpdateTeamCommand ToUpdateTeamCommand()
    {
        return new UpdateTeamCommand(Id, Name, (TeamCode)Code, Description);
    }
}

public sealed class UpdateTeamRequestValidator : CustomValidator<UpdateTeamRequest>
{
    public UpdateTeamRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Code)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(10)
            .Must(t => t.IsValidTeamCodeFormat())
                .WithMessage("Invalid code format. Team codes are uppercase letters and numbers only, 2-10 characters.");

        RuleFor(t => t.Description)
            .MaximumLength(1024);
    }
}
