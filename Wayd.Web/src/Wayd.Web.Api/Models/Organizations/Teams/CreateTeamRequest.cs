using Wayd.Common.Domain.Extensions.Organizations;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Application.Teams.Commands;

namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>Creates a team; <c>name</c> and <c>code</c> must each be unique across teams and teams of teams. The team starts with a Kanban, Count-sized operating model in the system time zone.</summary>
public sealed record CreateTeamRequest
{
    /// <summary>The team's name. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The team's short code: 2-10 uppercase letters and digits.</summary>
    public string Code { get; set; } = default!;

    /// <summary>What the team does; at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The day the team becomes active, in <c>YYYY-MM-DD</c> form. Required.</summary>
    public LocalDate ActiveDate { get; set; }

    public CreateTeamCommand ToCreateTeamCommand()
    {
        return new CreateTeamCommand(Name, (TeamCode)Code, Description, ActiveDate);
    }
}

public sealed class CreateTeamRequestValidator : CustomValidator<CreateTeamRequest>
{
    public CreateTeamRequestValidator()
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

        RuleFor(t => t.ActiveDate)
            .NotEmpty();
    }
}
