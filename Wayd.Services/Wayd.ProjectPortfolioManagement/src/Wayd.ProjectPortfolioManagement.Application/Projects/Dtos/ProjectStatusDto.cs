using System.ComponentModel.DataAnnotations;
using Wayd.ProjectPortfolioManagement.Domain.Enums;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>A project status, one of the fixed set the project statuses lookup returns.</summary>
public sealed record ProjectStatusDto
{
    /// <summary>The status's numeric value.</summary>
    public int Id { get; set; }

    /// <summary>The status's stable name, as status filters accept it.</summary>
    public ProjectStatus Code { get; set; }

    /// <summary>The status's display name, such as "Active" or "Completed".</summary>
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
