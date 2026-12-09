using Wayd.Planning.Application.PokerSessions.Commands;
using Wayd.Planning.Domain.Models.PlanningPoker;

namespace Wayd.Web.Api.Models.Planning.PokerSessions;

/// <summary>
/// The new label for a poker round. Refused for a round about a record, which takes its label from the record.
/// </summary>
public class UpdatePokerRoundLabelRequest
{
    /// <summary>Name for the item being estimated, at most 512 characters; null or omitted clears it.</summary>
    public string? Label { get; set; }

    public UpdatePokerRoundLabelCommand ToUpdatePokerRoundLabelCommand(Guid sessionId, Guid roundId)
    {
        return new UpdatePokerRoundLabelCommand(sessionId, roundId, Label);
    }
}

public sealed class UpdatePokerRoundLabelRequestValidator : CustomValidator<UpdatePokerRoundLabelRequest>
{
    public UpdatePokerRoundLabelRequestValidator()
    {
        RuleFor(r => r.Label).MaximumLength(PokerRound.LabelMaxLength);
    }
}
