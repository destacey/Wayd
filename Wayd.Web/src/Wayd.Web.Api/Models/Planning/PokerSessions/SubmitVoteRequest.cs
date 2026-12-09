using Wayd.Planning.Application.PokerSessions.Commands;

namespace Wayd.Web.Api.Models.Planning.PokerSessions;

/// <summary>
/// The caller's vote on a poker round that is in Voting; it replaces any vote the caller already cast.
/// </summary>
public class SubmitVoteRequest
{
    /// <summary>
    /// The vote; required, and one of the values on the session's scale version exactly as it lists them, a card
    /// such as <c>?</c> included.
    /// </summary>
    public string Value { get; set; } = default!;

    public SubmitVoteCommand ToSubmitVoteCommand(Guid sessionId, Guid roundId)
    {
        return new SubmitVoteCommand(sessionId, roundId, Value);
    }
}

public sealed class SubmitVoteRequestValidator : CustomValidator<SubmitVoteRequest>
{
    public SubmitVoteRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Value).NotEmpty().MaximumLength(32);
    }
}
