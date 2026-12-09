using Wayd.Planning.Application.Roadmaps.Commands;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// Where a roadmap activity sits: its parent activity and its position among that parent's child activities.
/// A different parent moves the activity there; the same parent reorders it.
/// </summary>
public sealed record UpdateRoadmapActivityPlacementRequest
{
    /// <summary>The roadmap's id; must match the roadmap id in the path.</summary>
    public Guid RoadmapId { get; set; }

    /// <summary>Id of the activity to place this one under, or null for the top level.</summary>
    public Guid? ParentId { get; set; }

    /// <summary>The activity's id; must match the item id in the path. Activities only.</summary>
    public Guid ItemId { get; set; }

    /// <summary>The activity's 1-based position among its siblings under <c>parentId</c>; greater than 0.</summary>
    public int Order { get; set; }

    public UpdateRoadmapActivityPlacementCommand ToUpdateRoadmapActivityPlacementCommand()
    {
        return new UpdateRoadmapActivityPlacementCommand(RoadmapId, ParentId, ItemId, Order);
    }
}

public sealed class UpdateRoadmapActivityPlacementRequestValidator : CustomValidator<UpdateRoadmapActivityPlacementRequest>
{
    public UpdateRoadmapActivityPlacementRequestValidator()
    {
        RuleFor(o => o.RoadmapId)
            .NotEmpty()
            .WithMessage("A valid roadmap id must be provided.");

        When(o => o.ParentId.HasValue, () =>
        {
            RuleFor(o => o.ParentId)
                .NotEmpty()
                .WithMessage("A valid parent activity id must be provided.");
        });

        RuleFor(o => o.ItemId)
            .NotEmpty()
            .WithMessage("A valid activity id must be provided.");

        RuleFor(o => o.Order)
            .GreaterThan(0)
            .WithMessage("Order must be greater than 0.");
    }
}
