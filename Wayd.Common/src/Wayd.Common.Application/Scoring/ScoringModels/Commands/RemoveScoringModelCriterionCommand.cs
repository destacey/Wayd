using Wayd.Common.Application.Persistence;
namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record RemoveScoringModelCriterionCommand(
    Guid ScoringModelId,
    Guid CriterionId)
    : ICommand;

public sealed class RemoveScoringModelCriterionCommandValidator : AbstractValidator<RemoveScoringModelCriterionCommand>
{
    public RemoveScoringModelCriterionCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.CriterionId)
            .NotEmpty();
    }
}

public sealed class RemoveScoringModelCriterionCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<RemoveScoringModelCriterionCommandHandler> logger)
    : ICommandHandler<RemoveScoringModelCriterionCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<RemoveScoringModelCriterionCommandHandler> _logger = logger;

    public async Task<Result> Handle(RemoveScoringModelCriterionCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Criteria)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var removeResult = model.RemoveCriterion(request.CriterionId, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (removeResult.IsFailure)
        {
            _logger.LogError("Unable to remove criterion from Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, removeResult.Error);
            return Result.Failure(removeResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Criterion {CriterionId} removed from Scoring Model version {ScoringModelVersionId}.", request.CriterionId, request.ScoringModelId);

        return Result.Success();
    }
}
