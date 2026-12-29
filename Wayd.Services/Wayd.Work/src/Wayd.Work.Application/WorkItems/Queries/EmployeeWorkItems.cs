using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>Which work items an employee's list holds, shared by the list and its count so the two agree.</summary>
internal static class EmployeeWorkItems
{
    /// <summary>
    /// Requirement-tier items assigned to the employee, narrowed by whichever filters are given. The done window
    /// includes both ends, and either end leaves out items with no done timestamp. Items in a deleted workspace are
    /// left out explicitly: the list reads the workspace, whose query filter drops them, but a count does not.
    /// </summary>
    public static IQueryable<WorkItem> Matching(
        IQueryable<WorkItem> workItems,
        Guid employeeId,
        StatusCategory[]? statusCategories,
        Instant? doneFrom,
        Instant? doneTo)
    {
        var query = workItems
            .Where(item => item.AssignedToId == employeeId)
            .Where(item => !item.Workspace.IsDeleted)
            .Where(item => item.Type.Level!.Tier == WorkTypeTier.Requirement);

        if (statusCategories?.Length > 0)
        {
            query = query.Where(item => statusCategories.Contains(item.StatusCategory));
        }

        if (doneFrom.HasValue)
        {
            query = query.Where(item => item.DoneTimestamp.HasValue && item.DoneTimestamp >= doneFrom.Value);
        }

        if (doneTo.HasValue)
        {
            query = query.Where(item => item.DoneTimestamp.HasValue && item.DoneTimestamp <= doneTo.Value);
        }

        return query;
    }
}
