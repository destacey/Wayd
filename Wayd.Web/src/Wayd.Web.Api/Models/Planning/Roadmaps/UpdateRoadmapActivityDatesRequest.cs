using Wayd.Planning.Application.Roadmaps.Commands;
using Wayd.Planning.Domain.Interfaces.Roadmaps;
using OneOf;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// New start and end dates for a roadmap activity. Sent with <c>$type</c> activity.
/// </summary>
public sealed record UpdateRoadmapActivityDatesRequest : UpdateRoadmapItemDatesRequest
{
    /// <summary>
    /// The Activity start date.
    /// </summary>
    public LocalDate Start { get; set; }

    /// <summary>
    /// The Activity end date.
    /// </summary>
    public LocalDate End { get; set; }

    public UpdateRoadmapItemDatesCommand ToUpdateRoadmapItemDatesCommand()
    {
        var dateUpdate = OneOf<IUpsertRoadmapActivityDateRange, IUpsertRoadmapMilestoneDate, IUpsertRoadmapTimeboxDateRange>.FromT0(new UpsertRoadmapActivityDateRangeAdapter(this));

        return new UpdateRoadmapItemDatesCommand(RoadmapId, ItemId, dateUpdate);
    }
}

public sealed class UpdateRoadmapActivityDatesRequestValidator : CustomValidator<UpdateRoadmapActivityDatesRequest>
{
    public UpdateRoadmapActivityDatesRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .NotNull()
            .Must((membership, end) => membership.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");
    }
}
