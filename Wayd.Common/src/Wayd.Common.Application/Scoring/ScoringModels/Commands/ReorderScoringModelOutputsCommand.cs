using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record ReorderScoringModelOutputsCommand(
    Guid ScoringModelId,
    List<Guid> OrderedOutputIds)
    : ICommand;

public sealed class ReorderScoringModelOutputsCommandValidator : AbstractValidator<ReorderScoringModelOutputsCommand>
{
    public ReorderScoringModelOutputsCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.OrderedOutputIds)
            .NotEmpty();
    }
}

public sealed class ReorderScoringModelOutputsCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ReorderScoringModelOutputsCommandHandler> logger)
    : ICommandHandler<ReorderScoringModelOutputsCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ReorderScoringModelOutputsCommandHandler> _logger = logger;

    public async Task<Result> Handle(ReorderScoringModelOutputsCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Criteria)
            .Include(x => x.Outputs)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var reorderResult = model.ReorderOutputs(request.OrderedOutputIds, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (reorderResult.IsFailure)
        {
            _logger.LogError("Unable to reorder outputs on Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, reorderResult.Error);
            return Result.Failure(reorderResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Outputs reordered on Scoring Model version {ScoringModelVersionId}.", request.ScoringModelId);

        return Result.Success();
    }
}
