using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// Counts of requirement-level work items by status category as of the end of one day, one entry of a daily progress
/// series. Removed items are not counted.
/// </summary>
public sealed record WorkItemProgressDailyRollupDto : WorkItemProgressRollupDto
{
    /// <summary>The calendar day, in the system time zone, the counts are as of the end of.</summary>
    public DateOnly Date { get; set; }

    public static WorkItemProgressDailyRollupDto Create(DateOnly date, int proposed, int active, int done)
    {
        return new WorkItemProgressDailyRollupDto
        {
            Date = date,
            Proposed = proposed,
            Active = active,
            Done = done
        };
    }

    public static WorkItemProgressDailyRollupDto CreateEmpty(DateOnly date)
    {
        return Create(date, 0, 0, 0);
    }

    /// <summary>
    /// One rollup per day from <paramref name="startDate"/> to <paramref name="endDate"/>, each counting the items
    /// proposed, active and done by the end of it. Timestamps fall on the day they read as in <paramref name="zone"/>,
    /// the zone the window's days are named in.
    /// </summary>
    public static List<WorkItemProgressDailyRollupDto> CreateList(DateOnly startDate, DateOnly endDate, List<WorkItemProgressStateDto> workItems, DateTimeZone zone)
    {
        if (startDate > endDate)
            throw new ArgumentException("Start date must be less than or equal to end date");

        var days = endDate.DayNumber - startDate.DayNumber + 1; // inclusive
        var data = Enumerable.Range(0, days)
            .Select(offset => CreateEmpty(startDate.AddDays(offset)))
            .ToList();

        var filteredWorkItems = workItems
            .Where(w => w.Tier == WorkTypeTier.Requirement
                && w.StatusCategory != StatusCategory.Removed) // temporary filter until we get the date from history
            .ToArray();

        foreach (var workItem in filteredWorkItems)
        {
            if ((workItem.StatusCategory is StatusCategory.Done or StatusCategory.Removed) && !workItem.DoneTimestamp.HasValue)
                throw new ArgumentException("Work item is in a terminal state but does not have a done timestamp");

            var created = DayOf(workItem.Created, zone);
            DateOnly? activatedTimestamp = workItem.ActivatedTimestamp.HasValue
                ? DayOf(workItem.ActivatedTimestamp.Value, zone)
                : null;
            DateOnly? doneTimestamp = workItem.DoneTimestamp.HasValue
                ? DayOf(workItem.DoneTimestamp.Value, zone)
                : null;

            int startIndex = Math.Max(0, created.DayNumber - startDate.DayNumber);
            for (int i = startIndex; i < days; i++)
            {
                if (workItem.StatusCategory == StatusCategory.Done && doneTimestamp <= data[i].Date)
                {
                    data[i].Done++;
                    continue;
                }
                // TODO: stop counting a removed item from the day it was removed, once history supplies that date.
                else if (activatedTimestamp.HasValue && activatedTimestamp <= data[i].Date)
                {
                    data[i].Active++;
                    continue;
                }
                data[i].Proposed++;
            }
        }

        return data;
    }

    private static DateOnly DayOf(Instant instant, DateTimeZone zone) => instant.InZone(zone).Date.ToDateOnly();
}
