using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Authorization;

/// <summary>
/// A part of Wayd whose hidden records an administrator sees only while they have elevated their access to it.
/// </summary>
/// <remarks>
/// The activity log keeps the names, and the history of admin access is read back from them: never rename or remove one.
/// </remarks>
public enum ElevationArea
{
    [Display(Name = "Roadmaps", Description = "Every private roadmap.", Order = 1)]
    Roadmaps = 1,

    [Display(Name = "Story Maps", Description = "Every private story map.", Order = 2)]
    StoryMaps = 2,

    [Display(Name = "Planning Poker", Description = "Every private poker session.", Order = 3)]
    PlanningPoker = 3,

    [Display(Name = "Demand Management", Description = "Every intake desk and the requests on it.", Order = 4)]
    DemandManagement = 4,

    /// <summary>Only for reading past admin access: no permission belongs to it, so it cannot be elevated.</summary>
    [Display(Name = "Time Away", Description = "The reason for anyone's time away.", Order = 5)]
    TimeAway = 5,
}
