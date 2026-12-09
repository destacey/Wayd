using Wayd.Organization.Application.TeamsOfTeams.Commands;

namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>Deactivates a team of teams from a date. Refused when it is already inactive, or when its own latest parent membership, or that of any team beneath it, is open-ended or ends after <c>inactiveDate</c>.</summary>
public sealed record DeactivateTeamOfTeamsRequest
{
    /// <summary>The team of teams' id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>The day the team of teams becomes inactive, as a calendar date (yyyy-MM-dd); must be after its active date.</summary>
    public LocalDate InactiveDate { get; set; }

    public DeactivateTeamOfTeamsCommand ToDeactivateTeamOfTeamsCommand()
    {
        return new DeactivateTeamOfTeamsCommand(Id, InactiveDate);
    }
}

public sealed class DeactivateTeamOfTeamsRequestValidator : CustomValidator<DeactivateTeamOfTeamsRequest>
{
    public DeactivateTeamOfTeamsRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Id)
            .NotEmpty();

        RuleFor(t => t.InactiveDate)
            .NotEmpty();
    }
}
