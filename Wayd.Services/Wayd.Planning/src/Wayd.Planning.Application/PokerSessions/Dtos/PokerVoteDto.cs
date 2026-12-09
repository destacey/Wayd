using Wayd.Common.Application.Identity.Users;
using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Planning.Application.PokerSessions.Dtos;

/// <summary>One participant's vote in a poker round.</summary>
public sealed record PokerVoteDto : IMapFrom<PokerVote>
{
    /// <summary>The vote's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The user who cast the vote.</summary>
    public UserNavigationDto? Participant { get; set; }
    /// <summary>The card voted, one of the values on the session's estimation scale version. An empty string when the round has not been revealed and the vote is not the caller's.</summary>
    public string Value { get; set; } = default!;
    /// <summary>When the vote was cast, or last changed.</summary>
    public Instant SubmittedOn { get; set; }
}
