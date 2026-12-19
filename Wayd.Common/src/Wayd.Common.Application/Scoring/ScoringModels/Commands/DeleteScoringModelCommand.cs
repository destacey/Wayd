using Wayd.Common.Application.Persistence;
namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>Deletes a scoring model that never had a version activated, with its draft; <c>Id</c> is its family's.</summary>
public sealed record DeleteScoringModelCommand(Guid Id) : ICommand;

public sealed class DeleteScoringModelCommandValidator : AbstractValidator<DeleteScoringModelCommand>
{
    public DeleteScoringModelCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}

public sealed class DeleteScoringModelCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<DeleteScoringModelCommandHandler> logger)
    : ICommandHandler<DeleteScoringModelCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<DeleteScoringModelCommandHandler> _logger = logger;

    public async Task<Result> Handle(DeleteScoringModelCommand request, CancellationToken cancellationToken)
    {
        var model = await _waydDbContext.ScoringModelFamilies
            .Include(f => f.Versions)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (model is null)
        {
            _logger.LogInformation("Scoring Model {ScoringModelId} not found.", request.Id);
            return Result.Failure("Scoring Model not found.");
        }

        var deleteResult = model.Delete(EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (deleteResult.IsFailure)
        {
            _logger.LogInformation("Scoring Model {ScoringModelId} cannot be deleted.", request.Id);
            return Result.Failure("Scoring Model cannot be deleted.");
        }

        _waydDbContext.ScoringModels.RemoveRange(model.Versions);
        _waydDbContext.ScoringModelFamilies.Remove(model);
        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scoring Model {ScoringModelId} deleted.", request.Id);

        return Result.Success();
    }
}
