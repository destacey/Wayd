using NodaTime;
using Wayd.Planning.Application.StoryMaps.Commands;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A new swim lane on a story map, added below the existing ones.
/// </summary>
public class AddSwimLaneRequest
{
    /// <summary>The swim lane's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public AddSwimLaneCommand ToCommand(Guid storyMapId) => new(storyMapId, Name);
}

public sealed class AddLaneRequestValidator : CustomValidator<AddSwimLaneRequest>
{
    public AddLaneRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new name for a story map swim lane. The default swim lane cannot be renamed.
/// </summary>
public class RenameSwimLaneRequest
{
    /// <summary>The swim lane's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public RenameSwimLaneCommand ToCommand(Guid storyMapId, Guid swimLaneId) => new(storyMapId, swimLaneId, Name);
}

public sealed class RenameLaneRequestValidator : CustomValidator<RenameSwimLaneRequest>
{
    public RenameLaneRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// A swim lane's descriptive start and end dates. They are labels only: nothing checks them against each other
/// or against the map.
/// </summary>
public class SetSwimLaneDatesRequest
{
    /// <summary>The swim lane's descriptive start day, or null to clear it.</summary>
    public LocalDate? StartDate { get; set; }

    /// <summary>The swim lane's descriptive end day, or null to clear it.</summary>
    public LocalDate? EndDate { get; set; }

    public SetSwimLaneDatesCommand ToCommand(Guid storyMapId, Guid swimLaneId) => new(storyMapId, swimLaneId, StartDate, EndDate);
}

/// <summary>
/// The new position of a swim lane on its story map. The default swim lane cannot be reordered.
/// </summary>
public class ReorderSwimLaneRequest
{
    /// <summary>
    /// The swim lane's position, counting the default swim lane, always first, as 0: values below 1 place it
    /// directly under the default swim lane, and a value past the end places it last.
    /// </summary>
    public int NewOrder { get; set; }

    public ReorderSwimLaneCommand ToCommand(Guid storyMapId, Guid swimLaneId) => new(storyMapId, swimLaneId, NewOrder);
}
