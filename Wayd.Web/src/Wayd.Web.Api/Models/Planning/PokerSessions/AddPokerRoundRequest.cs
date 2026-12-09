using Wayd.Planning.Application.PokerSessions.Commands;
using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Web.Api.Models.Planning.PokerSessions;

/// <summary>
/// A new round for a poker session: one item to estimate. The round opens in Voting, after the session's other
/// rounds.
/// </summary>
public class AddPokerRoundRequest
{
    /// <summary>Optional name for the item being estimated, such as a story's title or key; at most 512 characters.</summary>
    public string? Label { get; set; }

    /// <summary>
    /// Optional detail about what is being estimated, such as acceptance criteria or notes for the team; at most 4000 characters.
    /// </summary>
    public string? Description { get; set; }

    public AddPokerRoundCommand ToAddPokerRoundCommand(Guid sessionId)
    {
        return new AddPokerRoundCommand(sessionId, Label, Description);
    }
}

public sealed class AddPokerRoundRequestValidator : CustomValidator<AddPokerRoundRequest>
{
    public AddPokerRoundRequestValidator()
    {
        RuleFor(r => r.Label).MaximumLength(PokerRound.LabelMaxLength);
        RuleFor(r => r.Description).MaximumLength(PokerRound.DescriptionMaxLength);
    }
}
