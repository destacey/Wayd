using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>Where a business organization stands on a given day, worked out from its parent periods and never stored.</summary>
public enum BusinessOrganizationState
{
    [Display(Name = "Planned", Description = "The organization joins the tree on a later day.", Order = 1)]
    Planned = 1,

    [Display(Name = "Active", Description = "The organization is in the tree.", Order = 2)]
    Active = 2,

    [Display(Name = "Ended", Description = "The organization has left the tree and keeps its history.", Order = 3)]
    Ended = 3,
}
