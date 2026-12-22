using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record RemoveScoringScaleLevelCommand(
    Guid ScoringModelId,
    Guid ScaleId,
    Guid LevelId)
    : ICommand;

public sealed class RemoveScoringScaleLevelCommandValidator : AbstractValidator<RemoveScoringScaleLevelCommand>
{
    public RemoveScoringScaleLevelCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.ScaleId)
            .NotEmpty();

        RuleFor(x => x.LevelId)
            .NotEmpty();
    }
}

public sealed class RemoveScoringScaleLevelCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<RemoveScoringScaleLevelCommandHandler> logger)
    : ICommandHandler<RemoveScoringScaleLevelCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<RemoveScoringScaleLevelCommandHandler> _logger = logger;

    public async Task<Result> Handle(RemoveScoringScaleLevelCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Scales).ThenInclude(s => s.Levels)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var removeResult = model.RemoveScaleLevel(request.ScaleId, request.LevelId, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (removeResult.IsFailure)
        {
            _logger.LogError("Unable to remove rating level from Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, removeResult.Error);
            return Result.Failure(removeResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Rating level {LevelId} removed from scale {ScaleId} on Scoring Model version {ScoringModelVersionId}.", request.LevelId, request.ScaleId, request.ScoringModelId);

        return Result.Success();
    }
}
