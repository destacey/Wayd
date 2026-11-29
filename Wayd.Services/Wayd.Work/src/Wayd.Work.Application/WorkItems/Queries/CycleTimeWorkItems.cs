using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>What the team and employee cycle time reports share once they know their time zone.</summary>
internal static class CycleTimeWorkItems
{
    /// <summary>Days before the last day that a range starts when the caller names neither end.</summary>
    public const int DefaultLookbackDays = 90;

    public const string EndInFutureError = "The end date must not be in the future.";

    /// <summary>
    /// The range asked for, or the <see cref="DefaultLookbackDays"/> ending <paramref name="today"/> when it names
    /// neither end; fails when it ends after <paramref name="today"/>.
    /// </summary>
    public static Result<(LocalDate From, LocalDate To)> ResolveRange(LocalDate? from, LocalDate? to, LocalDate today)
    {
        var last = to ?? today;
        if (last > today)
            return Result.Failure<(LocalDate, LocalDate)>(EndInFutureError);

        return (from ?? last.PlusDays(-DefaultLookbackDays), last);
    }

    /// <summary>
    /// Requirement-tier items of <paramref name="scope"/> done at or after <paramref name="start"/> and before
    /// <paramref name="end"/>. Removed items also carry a done timestamp, so the status category is what leaves
    /// them out.
    /// </summary>
    public static Task<List<WorkItemListDto>> Load(
        IQueryable<WorkItem> scope,
        Instant start,
        Instant end,
        CancellationToken cancellationToken) =>
        scope
            .Where(w => w.Type.Level!.Tier == WorkTypeTier.Requirement)
            .Where(w => w.StatusCategory == StatusCategory.Done)
            .Where(w => w.DoneTimestamp >= start && w.DoneTimestamp < end)
            .OrderBy(w => w.StackRank)
            .ThenBy(w => w.Id)
            .ProjectToType<WorkItemListDto>()
            .ToListAsync(cancellationToken);
}
