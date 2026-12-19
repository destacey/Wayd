using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record ReorderScoringScalesCommand(
    Guid ScoringModelId,
    List<Guid> OrderedScaleIds)
    : ICommand;

public sealed class ReorderScoringScalesCommandValidator : AbstractValidator<ReorderScoringScalesCommand>
{
    public ReorderScoringScalesCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.OrderedScaleIds)
            .NotEmpty();
    }
}

public sealed class ReorderScoringScalesCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ReorderScoringScalesCommandHandler> logger)
    : ICommandHandler<ReorderScoringScalesCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ReorderScoringScalesCommandHandler> _logger = logger;

    public async Task<Result> Handle(ReorderScoringScalesCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Scales)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var reorderResult = model.ReorderScales(request.OrderedScaleIds, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (reorderResult.IsFailure)
        {
            _logger.LogError("Unable to reorder scales on Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, reorderResult.Error);
            return Result.Failure(reorderResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scales reordered on Scoring Model version {ScoringModelVersionId}.", request.ScoringModelId);

        return Result.Success();
    }
}
