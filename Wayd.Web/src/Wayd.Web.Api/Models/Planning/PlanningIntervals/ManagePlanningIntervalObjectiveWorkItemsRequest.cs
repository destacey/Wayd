using Wayd.Common.Domain.Enums;
using Wayd.Work.Application.WorkItems.Commands;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// The complete set of work items linked to a planning interval objective; it replaces the current links.
/// </summary>
public sealed record ManagePlanningIntervalObjectiveWorkItemsRequest
{
    /// <summary>The planning interval's id; must match the interval id in the path.</summary>
    public Guid PlanningIntervalId { get; set; }

    /// <summary>The objective's id; must match the objective id in the path.</summary>
    public Guid ObjectiveId { get; set; }

    /// <summary>
    /// Ids of every work item that should be linked to the objective. A linked item left out is unlinked, and an
    /// empty list unlinks them all.
    /// </summary>
    public IEnumerable<Guid> WorkItemIds { get; set; } = [];

    public ManageExternalObjectWorkItemsCommand ToManageExternalObjectWorkItemsCommand()
    {
        return new ManageExternalObjectWorkItemsCommand(PlanningIntervalId, ObjectiveId, SystemContext.PlanningPlanningIntervalObjective, WorkItemIds);
    }
}
