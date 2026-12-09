namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;

/// <summary>A project task priority, as the task priorities lookup returns it.</summary>
public sealed record TaskPriorityDto
{
    /// <summary>The value's numeric id.</summary>
    public int Id { get; set; }
    /// <summary>The display name, such as "High".</summary>
    public required string Name { get; set; }
    /// <summary>What the value means.</summary>
    public string? Description { get; set; }
    /// <summary>Display position among the values, lowest first.</summary>
    public int Order { get; set; }
}
