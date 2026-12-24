using Wayd.Common.Domain.Extensions.Organizations;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Application.TeamsOfTeams.Commands;

namespace Wayd.Web.Api.Models.Organizations.TeamsOfTeams;

/// <summary>Creates a team of teams; <c>name</c> and <c>code</c> must each be unique across teams and teams of teams. It starts with an operating model in the system time zone.</summary>
public sealed record CreateTeamOfTeamsRequest
{
    /// <summary>The name of the team of teams. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The short code of the team of teams: 2-10 uppercase letters and digits.</summary>
    public string Code { get; set; } = default!;

    /// <summary>What the team of teams does; at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The day the team of teams becomes active, in <c>YYYY-MM-DD</c> form. Required.</summary>
    public LocalDate ActiveDate { get; set; }

    /// <summary>
    /// The id of the business organization that owns the team of teams, for one with no other above it; null sets none, and
    /// the top of the business organization tree is the owner.
    /// </summary>
    public Guid? OwnerOrganizationId { get; set; }

    /// <summary>
    /// The first day it is the owner, in <c>YYYY-MM-DD</c> form; null is the active date. The organization must be in the tree from that
    /// day on.
    /// </summary>
    public LocalDate? OwnerStartsOn { get; set; }

    public CreateTeamOfTeamsCommand ToCreateTeamOfTeamsCommand()
    {
        TeamCode code = (TeamCode)Code;

        return new CreateTeamOfTeamsCommand(Name, code, Description, ActiveDate, OwnerOrganizationId, OwnerStartsOn);
    }
}

public sealed class CreateTeamOfTeamsRequestValidator : CustomValidator<CreateTeamOfTeamsRequest>
{
    public CreateTeamOfTeamsRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Code)
            .MinimumLength(2)
            .MaximumLength(10)
            .Must(t => t.IsValidTeamCodeFormat())
                .WithMessage("Invalid code format. Team codes are uppercase letters and numbers only, 2-10 characters.");

        RuleFor(t => t.Description)
            .MaximumLength(1024);

        RuleFor(t => t.ActiveDate)
            .NotEmpty();

        RuleFor(t => t.OwnerOrganizationId)
            .NotEqual(Guid.Empty);

        RuleFor(t => t.OwnerStartsOn)
            .Null()
            .When(t => t.OwnerOrganizationId is null)
            .WithMessage("An owner start date needs an owning business organization.");
    }
}
