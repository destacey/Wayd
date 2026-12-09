using Wayd.Planning.Application.PokerSessions.Commands;

namespace Wayd.Web.Api.Models.Planning.PokerSessions;

/// <summary>
/// The agreed estimate for a revealed poker round; setting it moves the round to Accepted.
/// </summary>
public class SetConsensusRequest
{
    /// <summary>
    /// The agreed estimate; required, and one of the values on the session's scale version, a card such as
    /// <c>?</c> included.
    /// </summary>
    public string Estimate { get; set; } = default!;

    public SetConsensusCommand ToSetConsensusCommand(Guid sessionId, Guid roundId)
    {
        return new SetConsensusCommand(sessionId, roundId, Estimate);
    }
}

public sealed class SetConsensusRequestValidator : CustomValidator<SetConsensusRequest>
{
    public SetConsensusRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Estimate).NotEmpty().MaximumLength(32);
    }
}
