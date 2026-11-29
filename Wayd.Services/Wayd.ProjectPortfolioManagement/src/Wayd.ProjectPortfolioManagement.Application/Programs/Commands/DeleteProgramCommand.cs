using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Links;
using Wayd.ProjectPortfolioManagement.Application.Projects;
using Wayd.ProjectPortfolioManagement.Domain;

namespace Wayd.ProjectPortfolioManagement.Application.Programs.Commands;

public sealed record DeleteProgramCommand(Guid Id) : ICommand, IRequireLinkedEmployee;

public sealed class DeleteProgramCommandValidator : AbstractValidator<DeleteProgramCommand>
{
    public DeleteProgramCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}

public sealed class DeleteProgramCommandHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    ILogger<DeleteProgramCommandHandler> logger,
    IDateTimeProvider dateTimeProvider,
    ILinkWriter linkWriter,
    IKpiWriter kpiWriter)
    : ICommandHandler<DeleteProgramCommand>
{
    private const string AppRequestName = nameof(DeleteProgramCommand);

    private readonly ILinkWriter _linkWriter = linkWriter;
    private readonly IKpiWriter _kpiWriter = kpiWriter;

    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<DeleteProgramCommandHandler> _logger = logger;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<Result> Handle(DeleteProgramCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var ppmActor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

            var program = await _ppmDbContext.Programs
                .Include(p => p.Roles)
                .Include(p => p.StrategicThemeTags)
                .Include(p => p.Projects)
                .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
            if (program is null)
            {
                _logger.LogInformation("Program {ProgramId} not found.", request.Id);
                return Result.Failure("Program not found.");
            }

            var portfolio = await _ppmDbContext.Portfolios
                    .Include(p => p.Roles)
                    .Include(p => p.Programs.Where(p => p.Id == request.Id))
                    .FirstOrDefaultAsync(p => p.Id == program.PortfolioId, cancellationToken);
            if (portfolio == null)
            {
                _logger.LogInformation("Portfolio with Id {PortfolioId} not found.", program.PortfolioId);
                return Result.Failure("Portfolio not found.");
            }

            var deleteResult = portfolio.DeleteProgram(program.Id, ppmActor, _dateTimeProvider.Now);
            if (deleteResult.IsFailure)
            {
                _logger.LogError("Error deleting program {ProgramId}. Error message: {Error}", request.Id, deleteResult.Error);
                return Result.Failure(deleteResult.Error);
            }

            var actor = ppmActor.ToEventActor();

            // A link has no foreign key to its record, so it would outlive the program.
            await _linkWriter.RemoveAll(PpmLinkOwners.Program.Key, program.Id, actor, cancellationToken);
            await _kpiWriter.RemoveAll(PpmKpiSubjects.Program.Key, program.Id, actor, cancellationToken);

            await _ppmDbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Program {ProgramId} deleted. Key: {ProgramKey}, Name: {ProgramName}", program.Id, program.Key, program.Name);

            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(ProjectSaves.StaleError);
        }
    }
}

