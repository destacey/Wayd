using Wayd.Planning.Application.Roadmaps.Commands;
using Wayd.Planning.Domain.Interfaces.Roadmaps;
using OneOf;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// New start and end dates for a roadmap timebox. Sent with <c>$type</c> timebox.
/// </summary>
public sealed record UpdateRoadmapTimeboxDatesRequest : UpdateRoadmapItemDatesRequest
{
    /// <summary>
    /// The Timebox start date.
    /// </summary>
    public LocalDate Start { get; set; }

    /// <summary>
    /// The Timebox end date.
    /// </summary>
    public LocalDate End { get; set; }

    public UpdateRoadmapItemDatesCommand ToUpdateRoadmapItemDatesCommand()
    {
        var dateUpdate = OneOf<IUpsertRoadmapActivityDateRange, IUpsertRoadmapMilestoneDate, IUpsertRoadmapTimeboxDateRange>.FromT2(new UpsertRoadmapTimeboxDateRangeAdapter(this));

        return new UpdateRoadmapItemDatesCommand(RoadmapId, ItemId, dateUpdate);
    }
}

public sealed class UpdateRoadmapTimeboxDatesRequestValidator : CustomValidator<UpdateRoadmapTimeboxDatesRequest>
{
    public UpdateRoadmapTimeboxDatesRequestValidator()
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
