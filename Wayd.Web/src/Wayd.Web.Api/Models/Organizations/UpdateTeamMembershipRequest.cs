using Wayd.Organization.Domain.Models;

namespace Wayd.Web.Api.Models.Organizations;

/// <summary>Changes the dates of a team's, or a team of teams', membership in its parent. Both dates are overwritten; the parent cannot be changed.</summary>
public sealed record UpdateTeamMembershipRequest
{
    /// <summary>Id of the child team or team of teams; must match the id in the route.</summary>
    public Guid TeamId { get; set; }

    /// <summary>Id of the membership to change; must match the membership id in the route.</summary>
    public Guid TeamMembershipId { get; set; }

    /// <summary>New first day of the membership, as a calendar date (yyyy-MM-dd). Required.</summary>
    public LocalDate Start { get; set; }

    /// <summary>New last day of the membership, as a calendar date (yyyy-MM-dd), on or after <c>start</c>. Omitting it makes the membership open-ended, so send the current end to keep it.</summary>
    public LocalDate? End { get; set; }

    public Organization.Application.Teams.Commands.UpdateTeamMembershipCommand ToTeamUpdateTeamMembershipCommand()
    {
        return new Organization.Application.Teams.Commands.UpdateTeamMembershipCommand(TeamId, TeamMembershipId, new MembershipDateRange(Start, End));
    }

    public Organization.Application.TeamsOfTeams.Commands.UpdateTeamMembershipCommand ToTeamOfTeamsUpdateTeamMembershipCommand()
    {
        return new Organization.Application.TeamsOfTeams.Commands.UpdateTeamMembershipCommand(TeamId, TeamMembershipId, new MembershipDateRange(Start, End));
    }
}

public sealed class UpdateTeamMembershipRequestValidator : CustomValidator<UpdateTeamMembershipRequest>
{
    public UpdateTeamMembershipRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.TeamId)
            .NotEmpty();

        RuleFor(t => t.TeamMembershipId)
            .NotEmpty();

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .Must((membership, end) => end == null || membership.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");
    }
}
