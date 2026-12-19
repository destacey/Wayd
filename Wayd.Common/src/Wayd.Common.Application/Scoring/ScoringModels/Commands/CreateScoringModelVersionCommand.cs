using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Commands;

/// <summary>
/// Creates the next version of a scoring model as a draft copied from its current version; <c>Id</c> is the model's
/// (its family's). Returns the new version's id.
/// </summary>
public sealed record CreateScoringModelVersionCommand(Guid Id, string? ChangeNote) : ICommand<Guid>;

public sealed class CreateScoringModelVersionCommandValidator : AbstractValidator<CreateScoringModelVersionCommand>
{
    public CreateScoringModelVersionCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.ChangeNote)
            .MaximumLength(256);
    }
}

public sealed class CreateScoringModelVersionCommandHandler(
    IWaydDbContext waydDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<CreateScoringModelVersionCommandHandler> logger)
    : ICommandHandler<CreateScoringModelVersionCommand, Guid>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<CreateScoringModelVersionCommandHandler> _logger = logger;

    public async Task<Result<Guid>> Handle(CreateScoringModelVersionCommand request, CancellationToken cancellationToken)
    {
        // Every version's contents: the copy is taken from the current one, which only the family knows.
        var family = await _waydDbContext.ScoringModelFamilies
            .Include(f => f.Versions).ThenInclude(v => v.Criteria)
            .Include(f => f.Versions).ThenInclude(v => v.Scales).ThenInclude(s => s.Levels)
            .Include(f => f.Versions).ThenInclude(v => v.Outputs)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);
        if (family is null)
        {
            _logger.LogInformation("Scoring Model {ScoringModelId} not found.", request.Id);
            return Result.Failure<Guid>("Scoring Model not found.");
        }

        var created = family.CreateVersion(request.ChangeNote, EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()), _dateTimeProvider.Now);
        if (created.IsFailure)
        {
            _logger.LogInformation("Unable to create a version of Scoring Model {ScoringModelId}.  Error message: {Error}", request.Id, created.Error);
            return Result.Failure<Guid>(created.Error);
        }

        await _waydDbContext.ScoringModels.AddAsync(created.Value, cancellationToken);
        var saved = await ScoringModelSaves.Save(_waydDbContext, cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<Guid>(saved.Error);
        }

        _logger.LogInformation("Scoring Model version {ScoringModelVersionId} created for Scoring Model {ScoringModelId}.", created.Value.Id, request.Id);

        return Result.Success(created.Value.Id);
    }
}
