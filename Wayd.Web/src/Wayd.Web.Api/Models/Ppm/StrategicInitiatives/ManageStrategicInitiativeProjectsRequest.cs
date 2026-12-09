using Wayd.ProjectPortfolioManagement.Application.StrategicInitiatives.Commands;

namespace Wayd.Web.Api.Models.Ppm.StrategicInitiatives;

/// <summary>Sets the complete set of projects linked to a strategic initiative as the work delivering it: projects not listed are unlinked, so an empty list unlinks every project. Rejected once the initiative is completed or canceled.</summary>
public sealed record ManageStrategicInitiativeProjectsRequest
{
    /// <summary>
    /// The ID of the strategic initiative to manage projects for.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The list of project IDs to be associated with the strategic initiative.
    /// </summary>
    public List<Guid> ProjectIds { get; set; } = [];

    public ManageStrategicInitiativeProjectsCommand ToManageStrategicInitiativeProjectsCommand()
    {
        return new ManageStrategicInitiativeProjectsCommand(Id, ProjectIds);
    }
}

public sealed class ManageStrategicInitiativeProjectsRequestValidator : AbstractValidator<ManageStrategicInitiativeProjectsRequest>
{
    public ManageStrategicInitiativeProjectsRequestValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.ProjectIds)
            .NotNull()
            .Must(ids => ids.All(id => id != Guid.Empty))
            .WithMessage("ProjectIds cannot contain empty GUIDs.");
    }
}
