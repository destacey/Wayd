using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>What counts as open backlog work, shared by the lists of it and the counts beside them so the two agree.</summary>
internal static class OpenWorkItems
{
    /// <summary>The status categories open work is in.</summary>
    public static readonly StatusCategory[] Categories = [StatusCategory.Proposed, StatusCategory.Active];

    /// <summary>
    /// Requirement-tier items of <paramref name="scope"/> in a Proposed or Active status category. Items in a deleted
    /// workspace are left out explicitly: a list reads the workspace, whose query filter drops them, but a count does not.
    /// </summary>
    public static IQueryable<WorkItem> In(IQueryable<WorkItem> scope) =>
        scope
            .Where(w => !w.Workspace.IsDeleted)
            .Where(w => w.Type.Level!.Tier == WorkTypeTier.Requirement)
            .Where(w => Categories.Contains(w.StatusCategory));
}
