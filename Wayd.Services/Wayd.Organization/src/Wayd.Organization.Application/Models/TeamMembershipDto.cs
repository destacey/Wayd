using NodaTime;

namespace Wayd.Organization.Application.Models;

/// <summary>A dated membership of a team or team of teams in a parent team of teams.</summary>
public record TeamMembershipDto
{
    /// <summary>The membership's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The team or team of teams that is the member.</summary>
    public required TeamNavigationDto Child { get; set; }
    /// <summary>The team of teams it belongs to.</summary>
    public required TeamNavigationDto Parent { get; set; }
    /// <summary>The first day of the membership.</summary>
    public LocalDate Start { get; set; }
    /// <summary>The last day of the membership, or null when it has no end.</summary>
    public LocalDate? End { get; set; }
    /// <summary>Where the membership stands today: Past, Active or Future.</summary>
    public required string State { get; set; }

    // TODO: do this with Mapster
    public static TeamMembershipDto Create(TeamMembership membership, LocalDate today)
    {
        return new TeamMembershipDto()
        {
            Id = membership.Id,
            Child = TeamNavigationDto.FromBaseTeam(membership.Source),
            Parent = TeamNavigationDto.FromBaseTeam(membership.Target),
            Start = membership.DateRange.Start,
            End = membership.DateRange.End,
            State = membership.StateOn(today).GetDisplayName()
        };
    }
}
