using Wayd.Planning.Application.StoryMaps.Commands;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A story map's new name and description. Refused for an archived map.
/// </summary>
public class UpdateStoryMapRequest
{
    /// <summary>The story map's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Description of what the map covers, at most 2048 characters; null or omitted clears it.</summary>
    public string? Description { get; set; }

    public UpdateStoryMapCommand ToUpdateStoryMapCommand(Guid id)
    {
        return new UpdateStoryMapCommand(id, Name, Description);
    }
}

public sealed class UpdateStoryMapRequestValidator : CustomValidator<UpdateStoryMapRequest>
{
    public UpdateStoryMapRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
        RuleFor(r => r.Description).MaximumLength(2048);
    }
}
