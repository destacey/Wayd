using CSharpFunctionalExtensions;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Planning.Domain.Interfaces.Roadmaps;
using NodaTime;

namespace Wayd.Planning.Domain.Models.Roadmaps;

public sealed class RoadmapMilestone : BaseRoadmapItem
{
    private RoadmapMilestone() { }

    internal RoadmapMilestone(Guid roadmapId, string name, string? description, LocalDate date, Guid? parentId, string? color)
    {
        RoadmapId = roadmapId;
        Name = name;
        Description = description;
        Type = RoadmapItemType.Milestone;
        Date = date;
        ParentId = parentId;
        Color = color;
    }

    public LocalDate Date { get; private set; }

    /// <summary>
    /// Updates the Roadmap Milestone.
    /// </summary>
    internal Result Update(IUpsertRoadmapMilestone roadmapMilestone, RoadmapActivity? parentActivity)
    {
        // TODO: updates go through the Roadmap so the domain can check permissions against it.

        if (ParentId != roadmapMilestone.ParentId)
        {
            var changeParentResult = ChangeParent(parentActivity);
            if (changeParentResult.IsFailure)
            {
                return changeParentResult;
            }
        }

        Name = roadmapMilestone.Name;
        Description = roadmapMilestone.Description;
        Date = roadmapMilestone.Date;
        Color = roadmapMilestone.Color;

        Parent?.RecalculateDateRangeFromChildren();

        return Result.Success();
    }

    /// <summary>
    /// Updates the date of the Roadmap Milestone.
    /// </summary>
    internal Result UpdateDate(IUpsertRoadmapMilestoneDate date)
    {
        Date = date.Date;
        Parent?.RecalculateDateRangeFromChildren();
        return Result.Success();
    }

    /// <summary>
    /// Shifts the Milestone's date by the given number of days (negative shifts earlier). Used when
    /// an ancestor Activity is moved as a whole and the entire subtree shifts with it.
    /// </summary>
    internal void ShiftDate(int days)
    {
        if (days == 0)
        {
            return;
        }

        Date = Date.PlusDays(days);
    }

    /// <summary>
    /// Creates a new Roadmap Milestone.
    /// </summary>
    internal static RoadmapMilestone Create(Guid roadmapId, Guid? parentId, IUpsertRoadmapMilestone milestone)
    {
        return new RoadmapMilestone(roadmapId, milestone.Name, milestone.Description, milestone.Date, parentId, milestone.Color);
    }
}
