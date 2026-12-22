using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>
/// Deletes a scoring model's draft version; <c>Id</c> is the version's. A model whose only version is its draft is
/// deleted with <see cref="DeleteScoringModelCommand"/> instead.
/// </summary>
public sealed record DeleteScoringModelVersionCommand(Guid Id) : ICommand;

public sealed class DeleteScoringModelVersionCommandValidator : AbstractValidator<DeleteScoringModelVersionCommand>
{
    public DeleteScoringModelVersionCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}

public sealed class DeleteScoringModelVersionCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<DeleteScoringModelVersionCommandHandler> logger)
    : ICommandHandler<DeleteScoringModelVersionCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<DeleteScoringModelVersionCommandHandler> _logger = logger;

    public async Task<Result> Handle(DeleteScoringModelVersionCommand request, CancellationToken cancellationToken)
    {
        var version = await _waydDbContext.ScoringModels
            .Include(v => v.Family).ThenInclude(f => f!.Versions)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);
        if (version is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.Id);
            return Result.Failure("Scoring Model version not found.");
        }

        var deleted = version.RequireFamily().DeleteVersion(version.Id, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (deleted.IsFailure)
        {
            _logger.LogInformation("Unable to delete Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.Id, deleted.Error);
            return deleted;
        }

        _waydDbContext.ScoringModels.Remove(deleted.Value);
        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scoring Model version {ScoringModelVersionId} deleted.", request.Id);

        return Result.Success();
    }
}
