namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>The work items linked to a record such as an objective, with their progress counts.</summary>
public sealed record WorkItemsSummaryDto
{
    /// <summary>Counts of the linked work items' work by status category.</summary>
    public required WorkItemProgressRollupDto ProgressSummary { get; set; }

    /// <summary>The work items linked to the record.</summary>
    public required IReadOnlyCollection<WorkItemListDto> WorkItems { get; set; }

    public static WorkItemsSummaryDto Create(WorkItemProgressRollupDto progressSummary, IReadOnlyCollection<WorkItemListDto> workItems)
    {
        return new WorkItemsSummaryDto
        {
            ProgressSummary = progressSummary,
            WorkItems = workItems
        };
    }
}
