using System.Text.Json.Serialization;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// A new roadmap item. The <c>$type</c> discriminator picks the kind: activity, milestone or timebox.
/// </summary>
[JsonDerivedType(typeof(CreateRoadmapActivityRequest), typeDiscriminator: "activity")]
[JsonDerivedType(typeof(CreateRoadmapMilestoneRequest), typeDiscriminator: "milestone")]
[JsonDerivedType(typeof(CreateRoadmapTimeboxRequest), typeDiscriminator: "timebox")]
public abstract record CreateRoadmapItemRequest
{
    /// <summary>
    /// The Roadmap Id the Roadmap Item belongs to.
    /// </summary>
    public Guid RoadmapId { get; set; }

    /// <summary>
    /// The name of the Roadmap Item.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// The description of the Roadmap Item.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The id of the Roadmap Item this one sits under, or null for a root item.
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// The color the Roadmap Item is drawn in.
    /// </summary>
    public string? Color { get; set; }
}

public sealed class CreateRoadmapItemRequestValidator : CustomValidator<CreateRoadmapItemRequest>
{
    public CreateRoadmapItemRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.RoadmapId)
            .NotEmpty();

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Description)
            .MaximumLength(2048);

        When(x => x.ParentId.HasValue, () =>
        {
            RuleFor(x => x.ParentId)
                .NotEmpty();
        });

        When(x => x.Color != null, () => RuleFor(x => x.Color)
            .IsHexColor());
    }
}
