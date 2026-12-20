using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>The work in progress every flow measure is drawn from, beside <see cref="CycleTimeWorkItems"/>'s completions.</summary>
internal static class FlowWorkItems
{
    /// <summary>Requirement-tier items of <paramref name="scope"/> in an In Progress-category status now.</summary>
    public static IQueryable<WorkItem> InProgress(IQueryable<WorkItem> scope) =>
        scope
            .Where(w => w.Type.Level!.Tier == WorkTypeTier.Requirement)
            .Where(w => w.StatusCategory == StatusCategory.Active);
}
