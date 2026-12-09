using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// Work item metrics for a single sprint, as item counts and as estimates in the sprint's sizing method. Only
/// requirement-tier work counts: tasks are left out, and bugs count only where the process puts them at the
/// requirement level.
/// </summary>
public sealed record SprintWorkItemMetricsDto
{
    /// <summary>The id of the sprint the metrics are for.</summary>
    public Guid SprintId { get; init; }

    /// <summary>
    /// The estimate the sprint is measured in: its team's sizing method on the sprint's planned start, or
    /// Count for a sprint with no team. Under Count every estimate equals its item count.
    /// </summary>
    public SizingMethod SizingMethod { get; init; }

    /// <summary>How many work items count toward the sprint.</summary>
    public int TotalWorkItems { get; init; }

    /// <summary>The sum of every item's estimate in <c>sizingMethod</c>; unestimated items add nothing.</summary>
    public double TotalEstimate { get; init; }

    /// <summary>How many of the work items are finished: in a Done or Removed status.</summary>
    public int CompletedWorkItems { get; init; }

    /// <summary>The sum of the finished items' estimates in <c>sizingMethod</c>.</summary>
    public double CompletedEstimate { get; init; }

    /// <summary>How many of the work items are in an Active status.</summary>
    public int InProgressWorkItems { get; init; }

    /// <summary>The sum of the active items' estimates in <c>sizingMethod</c>.</summary>
    public double InProgressEstimate { get; init; }

    /// <summary>How many of the work items are in a Proposed status.</summary>
    public int NotStartedWorkItems { get; init; }

    /// <summary>The sum of the proposed items' estimates in <c>sizingMethod</c>.</summary>
    public double NotStartedEstimate { get; init; }

    /// <summary>Items with no value in <c>sizingMethod</c>. An estimate of 0 is an estimate.</summary>
    public int UnestimatedWorkItems { get; init; }

    /// <summary>
    /// Cycle-time rollup for the sprint. Carries count and total so callers can
    /// aggregate across sprints without average-of-averages bias.
    /// </summary>
    public required CycleTimeSummary CycleTime { get; init; }

    /// <summary>
    /// Creates metrics from a list of work items for a specific sprint, measured in <paramref name="sizingMethod"/>.
    /// </summary>
    public static SprintWorkItemMetricsDto FromWorkItems(Guid sprintId, SizingMethod sizingMethod, IEnumerable<WorkItem> workItems)
    {
        var items = workItems.ToList();
        double Estimate(IEnumerable<WorkItem> bucket) => bucket.Sum(w => WorkItemEstimate.Of(sizingMethod, w) ?? 0);

        var completed = items.Where(w =>
            w.StatusCategory == StatusCategory.Done ||
            w.StatusCategory == StatusCategory.Removed).ToList();

        var inProgress = items.Where(w => w.StatusCategory == StatusCategory.Active).ToList();
        var notStarted = items.Where(w => w.StatusCategory == StatusCategory.Proposed).ToList();

        // Cycle time: only items moved to Done with a valid Activated→Done span
        var doneItems = items.Where(w =>
            w.StatusCategory == StatusCategory.Done &&
            w.ActivatedTimestamp.HasValue &&
            w.DoneTimestamp.HasValue &&
            w.DoneTimestamp.Value > w.ActivatedTimestamp.Value).ToList();

        var totalCycleTimeDays = doneItems.Sum(w =>
            (w.DoneTimestamp!.Value - w.ActivatedTimestamp!.Value).ToTimeSpan().TotalDays);

        return new SprintWorkItemMetricsDto
        {
            SprintId = sprintId,
            SizingMethod = sizingMethod,
            TotalWorkItems = items.Count,
            TotalEstimate = Estimate(items),
            CompletedWorkItems = completed.Count,
            CompletedEstimate = Estimate(completed),
            InProgressWorkItems = inProgress.Count,
            InProgressEstimate = Estimate(inProgress),
            NotStartedWorkItems = notStarted.Count,
            NotStartedEstimate = Estimate(notStarted),
            UnestimatedWorkItems = items.Count(w => WorkItemEstimate.Of(sizingMethod, w) is null),
            CycleTime = new CycleTimeSummary
            {
                WorkItemsCount = doneItems.Count,
                TotalCycleTimeDays = totalCycleTimeDays,
            },
        };
    }
}
