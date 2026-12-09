namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;

/// <summary>A project task type (Task or Milestone), as the task types lookup returns it.</summary>
public sealed record ProjectTaskTypeDto
{
    /// <summary>The value's numeric id.</summary>
    public int Id { get; set; }
    /// <summary>The display name, such as "Task" or "Milestone".</summary>
    public required string Name { get; set; }
    /// <summary>What the value means.</summary>
    public string? Description { get; set; }
    /// <summary>Display position among the values, lowest first.</summary>
    public int Order { get; set; }
}
