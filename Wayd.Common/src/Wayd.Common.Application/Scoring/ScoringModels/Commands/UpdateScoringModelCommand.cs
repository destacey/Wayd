using Wayd.Common.Application.Persistence;
namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>Renames or redescribes a scoring model; <c>Id</c> is its family's. Allowed until the model is archived.</summary>
public sealed record UpdateScoringModelCommand(
    Guid Id,
    string Name,
    string Description)
    : ICommand;

public sealed class UpdateScoringModelCommandValidator : AbstractValidator<UpdateScoringModelCommand>
{
    public UpdateScoringModelCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(1024);
    }
}

public sealed class UpdateScoringModelCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<UpdateScoringModelCommandHandler> logger)
    : ICommandHandler<UpdateScoringModelCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<UpdateScoringModelCommandHandler> _logger = logger;

    public async Task<Result> Handle(UpdateScoringModelCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModelFamilies
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model {ScoringModelId} not found.", request.Id);
            return Result.Failure("Scoring Model not found.");
        }

        var updateResult = model.Update(request.Name, request.Description, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (updateResult.IsFailure)
        {
            _logger.LogError("Unable to update Scoring Model {ScoringModelId}.  Error message: {Error}", model.Id, updateResult.Error);
            return Result.Failure(updateResult.Error);
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scoring Model {ScoringModelId} updated.", request.Id);

        return Result.Success();
    }
}
