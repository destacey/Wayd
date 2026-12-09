using Wayd.Work.Application.WorkTypeLevels.Commands;

namespace Wayd.Web.Api.Models.Work.WorkTypeLevels;

/// <summary>Adds a work type level to the bottom of the Portfolio tier, the only tier that takes new levels.</summary>
public sealed record CreateWorkTypeLevelRequest
{
    /// <summary>The name of the work type level, unique among levels.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The description of the work type level.</summary>
    public string? Description { get; set; }

    public CreateWorkTypeLevelCommand ToCreateWorkTypeLevelCommand()
    {
        return new CreateWorkTypeLevelCommand(Name, Description);
    }
}

public sealed class CreateWorkTypeLevelRequestValidator : CustomValidator<CreateWorkTypeLevelRequest>
{
    public CreateWorkTypeLevelRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(c => c.Description)
            .MaximumLength(1024);
    }
}
