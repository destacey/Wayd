using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record ReorderScoringScaleLevelsCommand(
    Guid ScoringModelId,
    Guid ScaleId,
    List<Guid> OrderedLevelIds)
    : ICommand;

public sealed class ReorderScoringScaleLevelsCommandValidator : AbstractValidator<ReorderScoringScaleLevelsCommand>
{
    public ReorderScoringScaleLevelsCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.ScaleId)
            .NotEmpty();

        RuleFor(x => x.OrderedLevelIds)
            .NotEmpty();
    }
}

public sealed class ReorderScoringScaleLevelsCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ReorderScoringScaleLevelsCommandHandler> logger)
    : ICommandHandler<ReorderScoringScaleLevelsCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ReorderScoringScaleLevelsCommandHandler> _logger = logger;

    public async Task<Result> Handle(ReorderScoringScaleLevelsCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Scales).ThenInclude(s => s.Levels)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var reorderResult = model.ReorderScaleLevels(request.ScaleId, request.OrderedLevelIds, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (reorderResult.IsFailure)
        {
            _logger.LogError("Unable to reorder rating levels on Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, reorderResult.Error);
            return Result.Failure(reorderResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Rating levels reordered on scale {ScaleId} on Scoring Model version {ScoringModelVersionId}.", request.ScaleId, request.ScoringModelId);

        return Result.Success();
    }
}
