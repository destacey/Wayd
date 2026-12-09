using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;

namespace Wayd.Web.Api.Models.Ppm.Projects;

/// <summary>Moves a project into a program of its portfolio, or out of its program.</summary>
public sealed record ChangeProjectProgramRequest
{
    /// <summary>
    /// The program to move the project into, which must be in the project's portfolio, or null to take it out of
    /// its program.
    /// </summary>
    public Guid? ProgramId { get; set; }

    public ChangeProjectProgramCommand ToChangeProjectProgramCommand(Guid id)
        => new ChangeProjectProgramCommand(id, ProgramId);
}
