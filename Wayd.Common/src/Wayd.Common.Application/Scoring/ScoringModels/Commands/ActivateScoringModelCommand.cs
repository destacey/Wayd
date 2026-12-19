using Wayd.Common.Application.Persistence;
namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>Activates a proposed version of a scoring model, making it the current one; <c>Id</c> is the version's.</summary>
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
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Criteria)
            .Include(x => x.Scales).ThenInclude(s => s.Levels)
            .Include(x => x.Outputs)
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.Id);
            return Result.Failure("Scoring Model not found.");
        }

        var activateResult = model.Activate(EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (activateResult.IsFailure)
        {
            _logger.LogError("Unable to activate Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.Id, activateResult.Error);

            return Result.Failure(activateResult.Error);
        }

        await _waydDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Scoring Model version {ScoringModelVersionId} activated.", request.Id);

        return Result.Success();
    }
}
