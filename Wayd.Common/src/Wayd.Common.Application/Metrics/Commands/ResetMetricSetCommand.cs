using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Metrics.Commands;

/// <summary>
/// Returns a record to its default set: drops its saved metric set, so it follows its default as that changes. The
/// change is recorded with both ends in the record's Activity. Succeeds, changing nothing, when it has no saved set.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
public sealed record ResetMetricSetCommand(string SubjectType, Guid SubjectId) : ICommand;

/// <summary>Rejects a missing subject type and an empty id.</summary>
public sealed class ResetMetricSetCommandValidator : CustomValidator<ResetMetricSetCommand>
{
    public ResetMetricSetCommandValidator()
    {
        RuleFor(c => c.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(c => c.SubjectId).NotEmpty();
    }
}

/// <summary>Asks the subject type whether the caller may change the record's metrics, then removes its saved set.</summary>
public sealed class ResetMetricSetCommandHandler(
    IKpisDbContext dbContext,
    MetricSubjectResolver resolver,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ResetMetricSetCommand>
{
    private readonly IKpisDbContext _dbContext = dbContext;
    private readonly MetricSubjectResolver _resolver = resolver;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    /// <inheritdoc/>
    public async Task<Result> Handle(ResetMetricSetCommand request, CancellationToken cancellationToken)
    {
        var resolved = await _resolver.Resolve(request.SubjectType, request.SubjectId, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure(resolved.Error);
        if (resolved.Value is not { } subject)
            return Result.Failure(MetricAccessErrors.NotFound);
        if (!subject.Subject.CanManage)
            return Result.Failure(MetricAccessErrors.CannotManage);

        var id = MetricSet.IdFor(subject.SubjectType, subject.SubjectId);
        var saved = await _dbContext.MetricSets.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (saved is null)
            return Result.Success();

        var actor = EventActor.User(_currentUser.GetUserId(), await _currentPrincipal.GetEmployeeId(cancellationToken));
        saved.Reset(subject.Descriptor, subject.Subject.DefaultChoices, actor, _dateTimeProvider.Now);

        // A deleted row's events are still captured on save, so the reset reaches the Activity log.
        _dbContext.MetricSets.Remove(saved);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A reset that met another reset finds the row gone, which is what both asked for; one that met a change
            // finds it still there.
            var remains = await _dbContext.MetricSets.AsNoTracking().AnyAsync(s => s.Id == id, cancellationToken);
            return remains ? Result.Failure(MetricAccessErrors.Conflict) : Result.Success();
        }

        return Result.Success();
    }
}
