using Wayd.Planning.Application.Roadmaps.Commands;
using Wayd.Planning.Application.Roadmaps.Dtos;
using Wayd.Planning.Domain.Interfaces.Roadmaps;
using OneOf;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// The full replacement values for a roadmap milestone. Sent with <c>$type</c> milestone.
/// </summary>
public sealed record UpdateRoadmapMilestoneRequest : UpdateRoadmapItemRequest
{
    /// <summary>
    /// The Milestone date.
    /// </summary>
    public LocalDate Date { get; set; }

    /// <summary>
    /// The request matching the milestone's current details, for applying a patch to.
    /// </summary>
    public static UpdateRoadmapMilestoneRequest FromDto(RoadmapMilestoneDetailsDto dto)
    {
        return new UpdateRoadmapMilestoneRequest
        {
            RoadmapId = dto.RoadmapId,
            ItemId = dto.Id,
            Name = dto.Name,
            Description = dto.Description,
            ParentId = dto.Parent?.Id,
            Color = dto.Color,
            Date = dto.Date
        };
    }

    /// <inheritdoc />
    public override UpdateRoadmapItemCommand ToUpdateRoadmapItemCommand()
    {
        return new UpdateRoadmapItemCommand(RoadmapId, ItemId, OneOf<IUpsertRoadmapActivity, IUpsertRoadmapMilestone, IUpsertRoadmapTimebox>.FromT1(new UpsertRoadmapMilestoneAdapter(this)));
    }
}

public sealed class UpdateRoadmapMilestoneRequestValidator : CustomValidator<UpdateRoadmapMilestoneRequest>
{
    public UpdateRoadmapMilestoneRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        Include(new UpdateRoadmapItemRequestValidator());

        RuleFor(t => t.Date)
            .NotEmpty();
    }
}
