using Wayd.Common.Application.Persistence;
namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>
/// Activates a proposed version of a scoring model, making it the current one and superseding the version it replaces;
/// <c>Id</c> is the version's.
/// </summary>
public sealed record ActivateScoringModelCommand(Guid Id) : ICommand;

public sealed class ActivateScoringModelCommandValidator : AbstractValidator<ActivateScoringModelCommand>
{
    public ActivateScoringModelCommandValidator()
    {
        RuleFor(v => v.Id)
            .NotEmpty();
    }
}

public sealed class ActivateScoringModelCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ActivateScoringModelCommandHandler> logger)
    : ICommandHandler<ActivateScoringModelCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ActivateScoringModelCommandHandler> _logger = logger;

    public async Task<Result> Handle(ActivateScoringModelCommand request, CancellationToken cancellationToken)
    {
        // The family with every version, so the one this replaces is superseded in the same save.
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Criteria)
            .Include(x => x.Scales).ThenInclude(s => s.Levels)
            .Include(x => x.Outputs)
            .Include(x => x.Family).ThenInclude(f => f!.Versions)
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.Id);
            return Result.Failure("Scoring Model not found.");
        }

        var activateResult = model.RequireFamily().ActivateVersion(model.Id, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (activateResult.IsFailure)
        {
            _logger.LogError("Unable to activate Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.Id, activateResult.Error);

            return Result.Failure(activateResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scoring Model version {ScoringModelVersionId} activated.", request.Id);

        return Result.Success();
    }
}
