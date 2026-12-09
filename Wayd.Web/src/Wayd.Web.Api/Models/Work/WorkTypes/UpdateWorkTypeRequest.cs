using Wayd.Work.Application.WorkTypes.Commands;

namespace Wayd.Web.Api.Models.Work.WorkTypes;

/// <summary>Changes a work type's description and level; moving it to a level of another tier changes where its work items appear. Its name cannot change, and an omitted description is cleared.</summary>
public sealed record UpdateWorkTypeRequest
{
    /// <summary>The work type's id; must match the id in the route.</summary>
    public int Id { get; set; }

    /// <summary>The description of the work type.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The work type level identifier.
    /// </summary>
    public int LevelId { get; set; }

    public UpdateWorkTypeCommand ToUpdateWorkTypeCommand()
    {
        return new UpdateWorkTypeCommand(Id, Description, LevelId);
    }
}

public sealed class UpdateWorkTypeRequestValidator : CustomValidator<UpdateWorkTypeRequest>
{
    public UpdateWorkTypeRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.Description)
            .MaximumLength(1024);

        RuleFor(c => c.LevelId)
            .GreaterThan(0);
    }
}
