using Wayd.Organization.Domain.Models;

namespace Wayd.Web.Api.Models.Organizations;

/// <summary>Places a team, or a team of teams, under a parent team of teams for a date range. The range must not overlap the child's other memberships, and both must be active.</summary>
public sealed record AddTeamMembershipRequest
{
    /// <summary>Id of the child team or team of teams; must match the id in the route.</summary>
    public Guid TeamId { get; set; }

    /// <summary>Id of the parent team of teams.</summary>
    public Guid ParentTeamId { get; set; }

    /// <summary>First day of the membership, as a calendar date (yyyy-MM-dd). Required.</summary>
    public LocalDate Start { get; set; }

    /// <summary>Last day of the membership, as a calendar date (yyyy-MM-dd), on or after <c>start</c>; null for open-ended.</summary>
    public LocalDate? End { get; set; }

    public Organization.Application.Teams.Commands.AddTeamMembershipCommand ToTeamAddParentTeamMembershipCommand()
    {
        return new Organization.Application.Teams.Commands.AddTeamMembershipCommand(TeamId, ParentTeamId, new MembershipDateRange(Start, End));
    }

    public Organization.Application.TeamsOfTeams.Commands.AddTeamMembershipCommand ToTeamOfTeamsAddParentTeamMembershipCommand()
    {
        return new Organization.Application.TeamsOfTeams.Commands.AddTeamMembershipCommand(TeamId, ParentTeamId, new MembershipDateRange(Start, End));
    }
}

public sealed class TeamMembershipRequestValidator : CustomValidator<AddTeamMembershipRequest>
{
    public TeamMembershipRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.TeamId)
            .NotEmpty();

        RuleFor(t => t.ParentTeamId)
            .NotEmpty();

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .Must((membership, end) => end == null || membership.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");
    }
}
