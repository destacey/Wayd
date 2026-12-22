using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>Changes a draft version's change note; <c>Id</c> is the version's.</summary>
public sealed record UpdateScoringModelVersionCommand(Guid Id, string? ChangeNote) : ICommand;

public sealed class UpdateScoringModelVersionCommandValidator : AbstractValidator<UpdateScoringModelVersionCommand>
{
    public UpdateScoringModelVersionCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.ChangeNote)
            .MaximumLength(256);
    }
}

public sealed class UpdateScoringModelVersionCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<UpdateScoringModelVersionCommandHandler> logger)
    : ICommandHandler<UpdateScoringModelVersionCommand>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<UpdateScoringModelVersionCommandHandler> _logger = logger;

    public async Task<Result> Handle(UpdateScoringModelVersionCommand request, CancellationToken cancellationToken)
    {
        var version = await _waydDbContext.ScoringModels
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);
        if (version is null)
        {
            _logger.LogInformation("Scoring Model version {ScoringModelVersionId} not found.", request.Id);
            return Result.Failure("Scoring Model version not found.");
        }

        var updated = version.UpdateChangeNote(request.ChangeNote, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (updated.IsFailure)
        {
            _logger.LogInformation("Unable to update Scoring Model version {ScoringModelVersionId}.  Error message: {Error}", request.Id, updated.Error);
            return updated;
        }

        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        _logger.LogInformation("Scoring Model version {ScoringModelVersionId} updated.", request.Id);

        return Result.Success();
    }
}
