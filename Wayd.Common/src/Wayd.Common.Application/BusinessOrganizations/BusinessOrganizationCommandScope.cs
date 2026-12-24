using System.Linq.Expressions;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations;

/// <summary>
/// What every command that changes business organizations shares: who is acting and when, the whole tree loaded under
/// its lock, and a save that reports a collision as a conflict.
/// </summary>
/// <remarks>Registered by Infrastructure; public because Wolverine's generated handlers construct it.</remarks>
public sealed class BusinessOrganizationCommandScope(
    IBusinessOrganizationsDbContext dbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider)
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    /// <summary>The business organization tables.</summary>
    public IBusinessOrganizationsDbContext DbContext => _dbContext;

    /// <summary>The caller, as the events record them.</summary>
    public EventActor Actor => EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId());

    /// <summary>The current moment, which the command stamps its changes with.</summary>
    public Instant Now => _dateTimeProvider.Now;

    /// <summary>Loads the whole tree, tracked. To change it, hold the tree's lock first, as <see cref="ChangeTree{T}"/> does.</summary>
    /// <param name="ownerships">
    /// Which ownerships the change can touch, since a company may have thousands. Null loads none, which is right only for
    /// adding organizations: a new one owns nothing.
    /// </param>
    public async Task<BusinessOrganizationTree> LoadTree(Expression<Func<RecordOwnership, bool>>? ownerships, CancellationToken cancellationToken) =>
        new(await _dbContext.BusinessOrganizations
                .Include(o => o.ParentPeriods)
                .ToListAsync(cancellationToken),
            ownerships is null
                ? []
                : await _dbContext.RecordOwnerships
                    .Include(o => o.Periods)
                    .Where(ownerships)
                    .ToListAsync(cancellationToken));

    /// <summary>
    /// Runs one change against the whole tree and saves it, one change at a time across every instance.
    /// </summary>
    /// <param name="ownerships">Which ownerships the change can touch, as for <see cref="LoadTree"/>.</param>
    /// <param name="change">Makes the change, and says whether the domain allowed it. Nothing is saved when it failed.</param>
    public async Task<Result<T>> ChangeTree<T>(
        Expression<Func<RecordOwnership, bool>>? ownerships, Func<BusinessOrganizationTree, Task<Result<T>>> change, CancellationToken cancellationToken) =>
        await ChangeInTurn(async () => await change(await LoadTree(ownerships, cancellationToken)), cancellationToken);

    /// <summary>
    /// Runs one change to one organization against the whole tree, as <see cref="ChangeTree{T}"/> does, with the ownership
    /// of every record it has owned or will own.
    /// </summary>
    public async Task<Result> ChangeOrganization(Guid id, Func<BusinessOrganization, BusinessOrganizationTree, Result> change, CancellationToken cancellationToken) =>
        await ChangeTree(
            o => o.Periods.Any(p => p.OrganizationId == id),
            tree => Task.FromResult(tree.Find(id) is { } organization
                ? change(organization, tree).Map(() => organization)
                : Result.Failure<BusinessOrganization>(BusinessOrganizationErrors.NotFound)),
            cancellationToken);

    /// <summary>
    /// Runs one change to the list of level labels and saves it. Changes to the list take turns, under the tree's lock:
    /// each saves only the labels it moved, so two orders saved at once would mix into one nobody asked for.
    /// </summary>
    /// <param name="change">Makes the change, and says whether it was allowed. Nothing is saved when it failed.</param>
    public Task<Result<T>> ChangeLabelList<T>(Func<Task<Result<T>>> change, CancellationToken cancellationToken) =>
        ChangeInTurn(change, cancellationToken);

    private async Task<Result<T>> ChangeInTurn<T>(Func<Task<Result<T>>> change, CancellationToken cancellationToken)
    {
        await using var unitOfWork = await _dbContext.BeginBusinessOrganizationTreeChange(cancellationToken);

        var changed = await change();
        if (changed.IsFailure)
            return changed;

        var saved = await Save(cancellationToken);
        if (saved.IsFailure)
            return Result.Failure<T>(saved.Error);

        await unitOfWork.CommitAsync(cancellationToken);

        return changed;
    }

    /// <summary>
    /// Confirms a level label exists and is active before an organization is given it. Null passes, and so does the
    /// label it already has.
    /// </summary>
    public async Task<Result> CheckLabelAssignable(Guid? labelId, Guid? currentLabelId, CancellationToken cancellationToken)
    {
        if (labelId is not { } id || id == currentLabelId)
            return Result.Success();

        var label = await _dbContext.BusinessOrganizationLevelLabels.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (label is null)
            return Result.Failure(BusinessOrganizationErrors.LabelNotFound);

        return label.IsActive ? Result.Success() : Result.Failure(BusinessOrganizationErrors.LabelInactive);
    }

    /// <summary>
    /// Saves, reporting a collision with another change as a conflict. Any other failed save is thrown.
    /// </summary>
    public async Task<Result> Save(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || DbUpdateErrors.IsUniqueViolation(ex) || DbUpdateErrors.IsForeignKeyViolation(ex))
        {
            return Result.Failure(BusinessOrganizationErrors.Conflict);
        }
    }
}
