using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record UpdateScoringScaleCommand(
    Guid ScoringModelId,
    Guid ScaleId,
    string Name)
    : ICommand;

public sealed class UpdateScoringScaleCommandValidator : AbstractValidator<UpdateScoringScaleCommand>
{
    public UpdateScoringScaleCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.ScaleId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(64);
    }
}

public sealed class UpdateScoringScaleCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<UpdateScoringScaleCommandHandler> logger)
    : ICommandHandler<UpdateScoringScaleCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<UpdateScoringScaleCommandHandler> _logger = logger;

    public async Task<Result> Handle(UpdateScoringScaleCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Scales)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure("Scoring Model not found.");
        }

        var updateResult = model.UpdateScale(request.ScaleId, request.Name, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (updateResult.IsFailure)
        {
            _logger.LogError("Unable to update scale on Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, updateResult.Error);
            return Result.Failure(updateResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scale {ScaleId} updated on Scoring Model version {ScoringModelVersionId}.", request.ScaleId, request.ScoringModelId);

        return Result.Success();
    }
}
