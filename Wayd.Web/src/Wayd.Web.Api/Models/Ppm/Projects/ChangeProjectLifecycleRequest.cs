using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;

namespace Wayd.Web.Api.Models.Ppm.Projects;

/// <summary>Replaces a project's lifecycle and all its stages, moving tasks to the new stages. The current stages' status, dates, progress and assignees are lost.</summary>
public sealed record ChangeProjectLifecycleRequest
{
    /// <summary>Id of the new lifecycle; it must be Active and differ from the project's current lifecycle.</summary>
    public Guid LifecycleId { get; set; }

    /// <summary>Maps each current project stage id to the id of a stage in the new lifecycle that receives its tasks. Every current stage holding tasks must be mapped and at least one entry is required; tasks in an unmapped stage go to the new lifecycle's first stage.</summary>
    public Dictionary<Guid, Guid> StageMapping { get; set; } = [];

    public ChangeProjectLifecycleCommand ToCommand(Guid projectId)
        => new(projectId, LifecycleId, StageMapping);
}

public sealed class ChangeProjectLifecycleRequestValidator : AbstractValidator<ChangeProjectLifecycleRequest>
{
    public ChangeProjectLifecycleRequestValidator()
    {
        RuleFor(x => x.LifecycleId)
            .NotEmpty();

        RuleFor(x => x.StageMapping)
            .NotNull()
            .NotEmpty();
    }
}
