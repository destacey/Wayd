using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

public sealed record AddScoringScaleLevelCommand(
    Guid ScoringModelId,
    Guid ScaleId,
    string Label,
    decimal Value)
    : ICommand<Guid>;

public sealed class AddScoringScaleLevelCommandValidator : AbstractValidator<AddScoringScaleLevelCommand>
{
    public AddScoringScaleLevelCommandValidator()
    {
        RuleFor(x => x.ScoringModelId)
            .NotEmpty();

        RuleFor(x => x.ScaleId)
            .NotEmpty();

        RuleFor(x => x.Label)
            .NotEmpty()
            .MaximumLength(64);
    }
}

public sealed class AddScoringScaleLevelCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<AddScoringScaleLevelCommandHandler> logger)
    : ICommandHandler<AddScoringScaleLevelCommand, Guid>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<AddScoringScaleLevelCommandHandler> _logger = logger;

    public async Task<Result<Guid>> Handle(AddScoringScaleLevelCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModels
            .Include(x => x.Scales).ThenInclude(s => s.Levels)
            .FirstOrDefaultAsync(r => r.Id == request.ScoringModelId, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.ScoringModelId);
            return Result.Failure<Guid>("Scoring Model not found.");
        }

        var addResult = model.AddScaleLevel(request.ScaleId, request.Label, request.Value, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (addResult.IsFailure)
        {
            _logger.LogError("Unable to add rating level to Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.ScoringModelId, addResult.Error);
            return Result.Failure<Guid>(addResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<Guid>(saved.Error);
        }

        _logger.LogInformation("Rating level {LevelId} added to scale {ScaleId} on Scoring Model version {ScoringModelVersionId}.", addResult.Value.Id, request.ScaleId, request.ScoringModelId);

        return Result.Success(addResult.Value.Id);
    }
}
