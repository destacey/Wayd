using Wayd.Planning.Application.Roadmaps.Commands;
using Wayd.Planning.Application.Roadmaps.Dtos;
using Wayd.Planning.Domain.Interfaces.Roadmaps;
using OneOf;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// The full replacement values for a roadmap activity. Sent with <c>$type</c> activity.
/// </summary>
public sealed record UpdateRoadmapActivityRequest : UpdateRoadmapItemRequest
{
    /// <summary>
    /// The Activity start date.
    /// </summary>
    public LocalDate Start { get; set; }

    /// <summary>
    /// The Activity end date.
    /// </summary>
    public LocalDate End { get; set; }

    /// <summary>
    /// The request matching the activity's current details, for applying a patch to.
    /// </summary>
    public static UpdateRoadmapActivityRequest FromDto(RoadmapActivityDetailsDto dto)
    {
        return new UpdateRoadmapActivityRequest
        {
            RoadmapId = dto.RoadmapId,
            ItemId = dto.Id,
            Name = dto.Name,
            Description = dto.Description,
            ParentId = dto.Parent?.Id,
            Color = dto.Color,
            Start = dto.Start,
            End = dto.End
        };
    }

    /// <inheritdoc />
    public override UpdateRoadmapItemCommand ToUpdateRoadmapItemCommand()
    {
        return new UpdateRoadmapItemCommand(RoadmapId, ItemId, OneOf<IUpsertRoadmapActivity, IUpsertRoadmapMilestone, IUpsertRoadmapTimebox>.FromT0(new UpsertRoadmapActivityAdapter(this)));
    }
}

public sealed class UpdateRoadmapActivityRequestValidator : CustomValidator<UpdateRoadmapActivityRequest>
{
    public UpdateRoadmapActivityRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        Include(new UpdateRoadmapItemRequestValidator());

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .NotNull()
            .Must((membership, end) => membership.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");
    }
}
