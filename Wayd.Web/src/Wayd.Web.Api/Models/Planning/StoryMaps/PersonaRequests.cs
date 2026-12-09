using Wayd.Planning.Application.StoryMaps.Commands;
using Wayd.Planning.Application.StoryMaps.Dtos;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A new persona on a story map: a kind of user that goals, steps and tasks can be tagged with.
/// </summary>
public class AddPersonaRequest
{
    /// <summary>The persona's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Optional description of who the persona is, at most 256 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The color the persona's tags are drawn in, as a hex code such as #4096FF; required.</summary>
    public string Color { get; set; } = default!;

    public AddPersonaCommand ToCommand(Guid storyMapId) => new(storyMapId, Name, Description, Color);
}

public sealed class AddPersonaRequestValidator : CustomValidator<AddPersonaRequest>
{
    public AddPersonaRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
        RuleFor(r => r.Description).MaximumLength(256);
        RuleFor(r => r.Color).NotEmpty()
            .IsHexColor();
    }
}

/// <summary>
/// The full replacement name, description and color for a story map persona.
/// </summary>
public class UpdatePersonaRequest
{
    /// <summary>The persona's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Description of who the persona is, at most 256 characters; null or omitted clears it.</summary>
    public string? Description { get; set; }

    /// <summary>The color the persona's tags are drawn in, as a hex code such as #4096FF; required.</summary>
    public string Color { get; set; } = default!;

    public UpdatePersonaCommand ToCommand(Guid storyMapId, Guid personaId) => new(storyMapId, personaId, Name, Description, Color);
}

public sealed class UpdatePersonaRequestValidator : CustomValidator<UpdatePersonaRequest>
{
    public UpdatePersonaRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
        RuleFor(r => r.Description).MaximumLength(256);
        RuleFor(r => r.Color).NotEmpty()
            .IsHexColor();
    }
}

/// <summary>
/// The new position of a persona in the story map's persona list.
/// </summary>
public class ReorderPersonaRequest
{
    /// <summary>The persona's 0-based position in the map's persona list; a value past the end places it last.</summary>
    public int NewOrder { get; set; }

    public ReorderPersonaCommand ToCommand(Guid storyMapId, Guid personaId) => new(storyMapId, personaId, NewOrder);
}

public sealed class ReorderPersonaRequestValidator : CustomValidator<ReorderPersonaRequest>
{
    public ReorderPersonaRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.NewOrder).GreaterThanOrEqualTo(0);
    }
}

/// <summary>
/// The complete set of personas tagged on a story map goal; it replaces the current set.
/// </summary>
public class SetGoalPersonasRequest
{
    /// <summary>
    /// Every persona tagged on the goal, replacing the current set.
    /// </summary>
    /// <remarks>A mutable list so a JSON Patch can append to it.</remarks>
    public List<Guid> PersonaIds { get; set; } = [];

    public SetGoalPersonasCommand ToCommand(Guid storyMapId, Guid goalId) => new(storyMapId, goalId, PersonaIds);

    /// <summary>
    /// The personas <paramref name="dto"/> is tagged with now: the record a JSON Patch is applied to.
    /// </summary>
    public static SetGoalPersonasRequest FromDto(StoryMapGoalDto dto) => new() { PersonaIds = [.. dto.PersonaIds] };
}

/// <summary>
/// Rejects an empty persona id, so a malformed patch fails validation rather than in the domain.
/// </summary>
public sealed class SetGoalPersonasRequestValidator : CustomValidator<SetGoalPersonasRequest>
{
    public SetGoalPersonasRequestValidator()
    {
        RuleFor(r => r.PersonaIds)
            .NotNull()
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
            .WithMessage("PersonaIds cannot contain empty GUIDs.");
    }
}

/// <summary>
/// The complete set of personas tagged on a story map step; it replaces the current set.
/// </summary>
public class SetStepPersonasRequest
{
    /// <summary>
    /// Every persona tagged on the step, replacing the current set.
    /// </summary>
    /// <remarks>A mutable list so a JSON Patch can append to it.</remarks>
    public List<Guid> PersonaIds { get; set; } = [];

    public SetStepPersonasCommand ToCommand(Guid storyMapId, Guid stepId) => new(storyMapId, stepId, PersonaIds);

    /// <summary>
    /// The personas <paramref name="dto"/> is tagged with now: the record a JSON Patch is applied to.
    /// </summary>
    public static SetStepPersonasRequest FromDto(StoryMapStepDto dto) => new() { PersonaIds = [.. dto.PersonaIds] };
}

/// <summary>
/// Rejects an empty persona id, so a malformed patch fails validation rather than in the domain.
/// </summary>
public sealed class SetStepPersonasRequestValidator : CustomValidator<SetStepPersonasRequest>
{
    public SetStepPersonasRequestValidator()
    {
        RuleFor(r => r.PersonaIds)
            .NotNull()
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
            .WithMessage("PersonaIds cannot contain empty GUIDs.");
    }
}
