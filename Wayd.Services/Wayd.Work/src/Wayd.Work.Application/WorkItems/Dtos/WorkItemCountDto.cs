namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>How many work items a list holds, for a reader that shows only the number.</summary>
/// <param name="Count">The number of work items the list would return.</param>
public sealed record WorkItemCountDto(int Count);
