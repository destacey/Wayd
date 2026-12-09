using Wayd.Common.Domain.Extensions.Organizations;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Application.TeamsOfTeams.Commands;

namespace Wayd.Web.Api.Models.Organizations.TeamOfTeams;

/// <summary>Replaces a team of teams' name, code and description; an omitted description is cleared.</summary>
public sealed record UpdateTeamOfTeamsRequest
{
    /// <summary>The team of teams' id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>The name of the team of teams. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The short code of the team of teams: 2-10 uppercase letters and digits.</summary>
    public string Code { get; set; } = default!;

    /// <summary>What the team of teams does; at most 1024 characters.</summary>
    public string? Description { get; set; }

    public UpdateTeamOfTeamsCommand ToUpdateTeamOfTeamsCommand()
    {
        return new UpdateTeamOfTeamsCommand(Id, Name, (TeamCode)Code, Description);
    }
}

public sealed class UpdateTeamOfTeamsRequestValidator : CustomValidator<UpdateTeamOfTeamsRequest>
{
    public UpdateTeamOfTeamsRequestValidator()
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
