using Wayd.Common.Application.Persistence;
namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record ReorderScoringModelCriteriaCommand(
    Guid ScoringModelId,
    List<Guid> OrderedCriterionIds)
    : ICommand;

public sealed class ReorderScoringModelCriteriaCommandValidator : AbstractValidator<ReorderScoringModelCriteriaCommand>
{
    public ReorderScoringModelCriteriaCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.OrderedCriterionIds)
            .NotEmpty();
    }
}

public sealed class ReorderScoringModelCriteriaCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ReorderScoringModelCriteriaCommandHandler> logger)
    : ICommandHandler<ReorderScoringModelCriteriaCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ReorderScoringModelCriteriaCommandHandler> _logger = logger;

    public async Task<Result> Handle(ReorderScoringModelCriteriaCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Criteria)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var reorderResult = model.ReorderCriteria(request.OrderedCriterionIds, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (reorderResult.IsFailure)
        {
            _logger.LogError("Unable to reorder criteria on Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, reorderResult.Error);
            return Result.Failure(reorderResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Criteria reordered on Scoring Model version {ScoringModelVersionId}.", request.ScoringModelId);

        return Result.Success();
    }
}
