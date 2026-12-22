using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Scoring.Enums;

// max length of 32 characters

/// <summary>
/// The lifecycle of one version of a scoring model (<see cref="ScoringModel"/>).
/// </summary>
public enum ScoringModelVersionState
{
    [Display(Name = "Proposed", Description = "A draft: being defined, editable and deletable.", Order = 1)]
    Proposed = 1,

    [Display(Name = "Active", Description = "The family's current version, used for new scores and locked so they stay comparable.", Order = 2)]
    Active = 2,

    [Display(Name = "Superseded", Description = "Replaced by a later version; kept read-only so the scores taken with it show what they were scored on.", Order = 3)]
    Superseded = 3
}
