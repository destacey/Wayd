using Wayd.Planning.Application.PokerSessions.Commands;

namespace Wayd.Web.Api.Models.Planning.PokerSessions;

/// <summary>
/// The full replacement name and estimation scale for a poker session that is not completed.
/// </summary>
public class UpdatePokerSessionRequest
{
    /// <summary>The session's name; required, at most 256 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// Id of the estimation scale the session votes on; required. Pass the current id to keep the scale and its
    /// version. It can change only while the session has no rounds, and only to an active scale.
    /// </summary>
    public Guid EstimationScaleId { get; set; }

    public UpdatePokerSessionCommand ToUpdatePokerSessionCommand(Guid id)
    {
        return new UpdatePokerSessionCommand(id, Name, EstimationScaleId);
    }
}

public sealed class UpdatePokerSessionRequestValidator : CustomValidator<UpdatePokerSessionRequest>
{
    public UpdatePokerSessionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Name)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(r => r.EstimationScaleId)
            .NotEmpty();
    }
}
