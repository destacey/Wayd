using System.ComponentModel.DataAnnotations;
using Wayd.ProjectPortfolioManagement.Domain.Enums;

namespace Wayd.ProjectPortfolioManagement.Application.StrategicInitiatives.Dtos;

/// <summary>A strategic initiative status, one of the fixed set the strategic initiative statuses lookup returns.</summary>
public sealed record StrategicInitiativeStatusDto
{
    /// <summary>The status's numeric value.</summary>
    public int Id { get; set; }

    /// <summary>The status's stable name, as status filters accept it.</summary>
    public StrategicInitiativeStatus Code { get; set; }

    /// <summary>The status's display name, such as "On Hold".</summary>
    [Required]
    public required string Name { get; set; }

    /// <summary>What the status means.</summary>
    public string? Description { get; set; }

    /// <summary>Display position among the statuses, lowest first.</summary>
    public int Order { get; set; }

    /// <summary>The lifecycle category the status falls in: NotStarted, Active, Completed or Canceled.</summary>
    [Required]
    public required string LifecycleCategory { get; set; }
}
