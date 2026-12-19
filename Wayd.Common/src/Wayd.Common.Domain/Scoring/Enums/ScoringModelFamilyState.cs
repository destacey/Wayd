using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Scoring.Enums;

// max length of 32 characters

/// <summary>
/// The lifecycle of a <see cref="ScoringModelFamily"/>: whether it can still be assigned to portfolios and desks.
/// </summary>
public enum ScoringModelFamilyState
{
    [Display(Name = "Active", Description = "The scoring model can be assigned once it has an active version.", Order = 1)]
    Active = 1,

    [Display(Name = "Archived", Description = "The scoring model can no longer be assigned; portfolios and desks already using it keep scoring with its current version.", Order = 2)]
    Archived = 2
}
