using Wayd.Common.Application.Attachments;
using Wayd.Common.Application.Discussions;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Links;
using Wayd.ProjectPortfolioManagement.Domain;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Commands;

public sealed record DeleteProjectCommand(Guid Id) : ICommand, IRequireLinkedEmployee;

public sealed class DeleteProjectCommandValidator : AbstractValidator<DeleteProjectCommand>
{
    public DeleteProjectCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}

public sealed class DeleteProjectCommandHandler(IProjectPortfolioManagementDbContext projectPortfolioManagementDbContext, ICurrentPrincipal currentPrincipal, ICurrentUser currentUser, ILogger<DeleteProjectCommandHandler> logger, IDateTimeProvider dateTimeProvider, IDiscussionWriter discussionWriter, ILinkWriter linkWriter, IMarkdownAttachments markdownAttachments, IKpiWriter kpiWriter) : ICommandHandler<DeleteProjectCommand>
{
    private const string AppRequestName = nameof(DeleteProjectCommand);
    private readonly IProjectPortfolioManagementDbContext _projectPortfolioManagementDbContext = projectPortfolioManagementDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<DeleteProjectCommandHandler> _logger = logger;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IDiscussionWriter _discussionWriter = discussionWriter;
    private readonly ILinkWriter _linkWriter = linkWriter;
    private readonly IKpiWriter _kpiWriter = kpiWriter;
    private readonly IMarkdownAttachments _markdownAttachments = markdownAttachments;

    public async Task<Result> Handle(DeleteProjectCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var ppmActor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

            var project = await _projectPortfolioManagementDbContext.Projects
                .Include(p => p.Roles)
                .Include(p => p.StrategicThemeTags)
                .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
            if (project is null)
            {
                _logger.LogInformation("Project {ProjectId} not found.", request.Id);
                return Result.Failure("Project not found.");
            }

            var portfolioQuery = _projectPortfolioManagementDbContext.Portfolios
                    .Include(p => p.Roles)
                    .Include(p => p.Projects.Where(p => p.Id == request.Id))
                        // CanBeDeleted reads the status history. Without this it reads as empty and a
                        // reverted project looks like one that never ran.
                        .ThenInclude(p => p.StatusHistory)
                    // The rest of the project relationships are already include from the initial project query
                    .AsQueryable();
            if (project.ProgramId.HasValue)
            {
                portfolioQuery = portfolioQuery
                    .Include(p => p.Programs.Where(p => p.Id == project.ProgramId))
                        .ThenInclude(p => p.Roles);
            }

            var portfolio = await portfolioQuery
                    .FirstOrDefaultAsync(p => p.Id == project.PortfolioId, cancellationToken);
            if (portfolio == null)
            {
                _logger.LogInformation("Portfolio with Id {PortfolioId} not found.", project.PortfolioId);
                return Result.Failure("Portfolio not found.");
            }

            var deleteResult = portfolio.DeleteProject(project.Id, ppmActor, _dateTimeProvider.Now);
            if (deleteResult.IsFailure)
            {
                _logger.LogError("Error deleting project {ProjectId}. Error message: {Error}", request.Id, deleteResult.Error);
                return Result.Failure(deleteResult.Error);
            }

            var actor = ppmActor.ToEventActor();

            // The database cascades a project's tasks but not their dependencies, so a cascade alone fails on the
            // dependency foreign keys. Tracked, the tasks and every dependency between them are deleted by EF.
            // Each dependency joins two tasks of one project, so its predecessor's successors reach all of them.
            await _projectPortfolioManagementDbContext.ProjectTasks
                .Where(t => t.ProjectId == project.Id)
                .Include(t => t.Successors)
                .LoadAsync(cancellationToken);

            // Channels, links and images have no foreign key to their record, so they would outlive the project.
            await _discussionWriter.DeleteChannel(PpmDiscussionChannels.Project.Key, project.Id, actor, cancellationToken);
            await _linkWriter.RemoveAll(PpmLinkOwners.Project.Key, project.Id, actor, cancellationToken);
            await _kpiWriter.RemoveAll(PpmKpiSubjects.Project.Key, project.Id, actor, cancellationToken);
            await _markdownAttachments.RemoveAll(PpmFollowOwners.Project.Key, project.Id, cancellationToken);
            await _projectPortfolioManagementDbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Project {ProjectId} deleted. Key: {ProjectKey}, Name: {ProjectName}", project.Id, project.Key.Value, project.Name);

            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ProjectSaves.StaleError);
        }
    }
}

