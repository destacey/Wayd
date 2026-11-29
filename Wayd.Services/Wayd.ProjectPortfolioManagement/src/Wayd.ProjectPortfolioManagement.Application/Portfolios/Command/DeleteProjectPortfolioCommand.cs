using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Links;
using Wayd.ProjectPortfolioManagement.Domain;

namespace Wayd.ProjectPortfolioManagement.Application.Portfolios.Command;

public sealed record DeleteProjectPortfolioCommand(Guid Id) : ICommand, IRequireLinkedEmployee;

public sealed class DeleteProjectPortfolioCommandValidator : AbstractValidator<DeleteProjectPortfolioCommand>
{
    public DeleteProjectPortfolioCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}

public sealed class DeleteProjectPortfolioCommandHandler(IProjectPortfolioManagementDbContext projectPortfolioManagementDbContext, ICurrentPrincipal currentPrincipal, ICurrentUser currentUser, ILogger<DeleteProjectPortfolioCommandHandler> logger, IDateTimeProvider dateTimeProvider, ILinkWriter linkWriter, IKpiWriter kpiWriter) : ICommandHandler<DeleteProjectPortfolioCommand>
{
    private readonly ILinkWriter _linkWriter = linkWriter;
    private readonly IKpiWriter _kpiWriter = kpiWriter;

    private readonly IProjectPortfolioManagementDbContext _projectPortfolioManagementDbContext = projectPortfolioManagementDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<DeleteProjectPortfolioCommandHandler> _logger = logger;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<Result> Handle(DeleteProjectPortfolioCommand request, CancellationToken cancellationToken)
    {
        var ppmActor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

        var portfolio = await _projectPortfolioManagementDbContext.Portfolios
            .Include(p => p.Roles)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (portfolio is null)
        {
            _logger.LogInformation("Project Portfolio {ProjectPortfolioId} not found.", request.Id);
            return Result.Failure("Project Portfolio not found.");
        }

        var deleteResult = portfolio.Delete(ppmActor, _dateTimeProvider.Now);
        if (deleteResult.IsFailure)
        {
            _logger.LogInformation("Project Portfolio {ProjectPortfolioId} cannot be deleted. Error message: {Error}", request.Id, deleteResult.Error);
            return Result.Failure(deleteResult.Error);
        }

        _projectPortfolioManagementDbContext.Portfolios.Remove(portfolio);
        var actor = ppmActor.ToEventActor();

        // A link has no foreign key to its record, so it would outlive the portfolio.
        await _linkWriter.RemoveAll(PpmLinkOwners.Portfolio.Key, portfolio.Id, actor, cancellationToken);
        await _kpiWriter.RemoveAll(PpmKpiSubjects.Portfolio.Key, portfolio.Id, actor, cancellationToken);
        await _projectPortfolioManagementDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Project Portfolio {ProjectPortfolioId} deleted.", request.Id);

        return Result.Success();
    }
}
