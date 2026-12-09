using Wayd.Common.Domain.Enums;
using Wayd.Planning.Application.Roadmaps.Commands;

namespace Wayd.Web.Api.Models.Planning.Roadmaps;

/// <summary>
/// A new roadmap, with its dates, owners and visibility.
/// </summary>
public sealed record CreateRoadmapRequest
{
    /// <summary>
    /// The name of the Roadmap.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// The description of the Roadmap.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The Roadmap start date.
    /// </summary>
    public LocalDate Start { get; set; }

    /// <summary>
    /// The Roadmap end date.
    /// </summary>
    public LocalDate End { get; set; }

    /// <summary>
    /// The owners of the Roadmap: employee ids, which must include the caller's own.
    /// </summary>
    public List<Guid> OwnerIds { get; set; } = default!;

    /// <summary>
    /// The Roadmap's visibility: 1 Public, which all users can see, or 2 Private, which only its owners and Roadmaps
    /// administrators can see.
    /// </summary>
    public int VisibilityId { get; set; }

    public CreateRoadmapCommand ToCreateRoadmapCommand()
    {
        return new CreateRoadmapCommand(Name, Description, new LocalDateRange(Start, End), OwnerIds, (Visibility)VisibilityId);
    }
}

public sealed class CreateRoadmapRequestValidator : CustomValidator<CreateRoadmapRequest>
{
    public CreateRoadmapRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Description)
            .MaximumLength(2048);

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .NotNull()
            .Must((roadmap, end) => roadmap.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");

        RuleFor(t => t.OwnerIds)
            .NotEmpty();

        RuleForEach(t => t.OwnerIds)
            .NotEmpty();

        RuleFor(t => (Visibility)t.VisibilityId)
            .IsInEnum()
            .WithMessage("A valid visibility must be selected.");
    }
}
