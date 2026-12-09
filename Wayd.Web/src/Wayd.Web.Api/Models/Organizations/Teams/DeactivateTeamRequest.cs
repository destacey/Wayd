using Wayd.Organization.Application.Teams.Commands;

namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>Deactivates a team from a date. Refused when the team is already inactive or its latest team-of-teams membership is open-ended or ends after <c>inactiveDate</c>.</summary>
public sealed record DeactivateTeamRequest
{
    /// <summary>The team's id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>The day the team becomes inactive, as a calendar date (yyyy-MM-dd); must be after the team's active date.</summary>
    public LocalDate InactiveDate { get; set; }

    public DeactivateTeamCommand ToDeactivateTeamCommand()
    {
        return new DeactivateTeamCommand(Id, InactiveDate);
    }
}

public sealed class DeactivateTeamRequestValidator : CustomValidator<DeactivateTeamRequest>
{
    public DeactivateTeamRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Id)
            .NotEmpty();

        RuleFor(t => t.InactiveDate)
            .NotEmpty();
    }
}
