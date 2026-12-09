using Wayd.Common.Extensions;
using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Planning.Application.PokerSessions.Dtos;

/// <summary>One round of a poker session: one thing being estimated, with its votes and the estimate agreed on.</summary>
public sealed record PokerRoundDto : IMapFrom<PokerRound>
{
    /// <summary>The round's id.</summary>
    public Guid Id { get; set; }
    /// <summary>
    /// What is being estimated, in a line. For a round about a record, the record's title as it read when the
    /// round was added.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// The record the round estimates, or null for a round about whatever its label describes. A round about a
    /// record takes its label and description from the record, and neither can be edited.
    /// </summary>
    public PokerRoundSubjectDto? Subject { get; set; }
    /// <summary>
    /// Optional detail about what is being estimated, such as acceptance criteria or notes for the team. For a
    /// round about a record, the record's description as it read when the round was added.
    /// </summary>
    public string? Description { get; set; }
    /// <summary>Where the round stands, by display name: Voting, Revealed (votes shown, no estimate agreed yet) or Accepted (a consensus estimate is set).</summary>
    public required string Status { get; set; }
    /// <summary>The estimate the facilitator accepted once the votes were revealed, or null until the round is Accepted. Cleared when the round is reset.</summary>
    public string? ConsensusEstimate { get; set; }

    /// <summary>
    /// What came of last publishing the consensus to the record the round estimates, or null when it has not been
    /// published since the round was last accepted.
    /// </summary>
    public PokerRoundPublicationDto? Publication { get; set; }
    /// <summary>The round's position in the session, from 0 in the order rounds were added; rounds are listed by it.</summary>
    public int Order { get; set; }
    /// <summary>How many votes have been cast in the round, revealed or not.</summary>
    public int VoteCount { get; set; }
    /// <summary>The votes cast in the round. Until the round is revealed, every value but the caller's own is an empty string.</summary>
    public required List<PokerVoteDto> Votes { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<PokerRound, PokerRoundDto>()
            .Map(dest => dest.Status, src => src.Status.GetDisplayName())
            .Map(dest => dest.VoteCount, src => src.Votes.Count);
    }
}
