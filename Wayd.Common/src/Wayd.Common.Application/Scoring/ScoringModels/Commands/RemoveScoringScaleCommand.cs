using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record RemoveScoringScaleCommand(
    Guid ScoringModelId,
    Guid ScaleId)
    : ICommand;

public sealed class RemoveScoringScaleCommandValidator : AbstractValidator<RemoveScoringScaleCommand>
{
    public RemoveScoringScaleCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.ScaleId)
            .NotEmpty();
    }
}

public sealed class RemoveScoringScaleCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<RemoveScoringScaleCommandHandler> logger)
    : ICommandHandler<RemoveScoringScaleCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<RemoveScoringScaleCommandHandler> _logger = logger;

    public async Task<Result> Handle(RemoveScoringScaleCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Scales)
            .Include(x => x.Criteria)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var removeResult = model.RemoveScale(request.ScaleId, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (removeResult.IsFailure)
        {
            _logger.LogError("Unable to remove scale from Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, removeResult.Error);
            return Result.Failure(removeResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scale {ScaleId} removed from Scoring Model version {ScoringModelVersionId}.", request.ScaleId, request.ScoringModelId);

        return Result.Success();
    }
}
