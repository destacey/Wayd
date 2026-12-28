namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>An employee's assigned work in figures only, without the work items behind them.</summary>
public sealed record EmployeeWorkSummaryDto
{
    /// <summary>Requirement-tier work items assigned to the employee in a Proposed or Active status category.</summary>
    public int OpenWorkItemsCount { get; init; }

    /// <summary>
    /// The cycle time of the work items the employee's cycle time report covers by default: those done in the
    /// 90 days before today, through today, in the system time zone. Items without a cycle time, never activated or
    /// done no later than they were activated, are not counted here, though the
    /// cycle time endpoint still returns them.
    /// </summary>
    public required CycleTimeSummary CycleTime { get; init; }
}
