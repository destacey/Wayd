using System.ComponentModel.DataAnnotations;

namespace Wayd.Planning.Domain.Enums;

/// <summary>
/// Where a poker round stands: taking votes, revealed, or with its consensus estimate accepted.
/// </summary>
// Stored by name in a varchar(32) column: keep member names within 32 characters.
public enum PokerRoundStatus
{
    [Display(Name = "Voting", Description = "The round is currently accepting votes.", Order = 1)]
    Voting = 1,

    [Display(Name = "Revealed", Description = "The votes have been revealed.", Order = 2)]
    Revealed = 2,

    [Display(Name = "Accepted", Description = "The consensus estimate has been accepted.", Order = 3)]
    Accepted = 3,
}
