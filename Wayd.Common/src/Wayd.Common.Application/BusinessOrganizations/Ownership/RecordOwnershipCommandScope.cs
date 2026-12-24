using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// What every command that sets a record's owner shares: whether the caller may, that the record has no parent on the
/// day, and the change made against the whole tree under its lock.
/// </summary>
/// <remarks>Registered by Infrastructure; public because Wolverine's generated handlers construct it.</remarks>
public sealed class RecordOwnershipCommandScope(BusinessOrganizationCommandScope treeScope, OwnershipSubjectResolver subjects)
{
    private readonly BusinessOrganizationCommandScope _treeScope = treeScope;
    private readonly OwnershipSubjectResolver _subjects = subjects;

    /// <summary>The caller, as the events record them.</summary>
    public EventActor Actor => _treeScope.Actor;

    /// <summary>The current moment, which the command stamps its changes with.</summary>
    public Instant Now => _treeScope.Now;

    /// <summary>Runs one change to one record's ownership and saves it, in turn with every change to the tree.</summary>
    /// <param name="change">Makes the change, and says whether it was allowed. Nothing is saved when it failed.</param>
    public async Task<Result> Change(
        string subjectType, Guid subjectId, Func<BusinessOrganizationTree, IOwnershipSubjectType, Task<Result>> change, CancellationToken cancellationToken)
    {
        var type = _subjects.Find(subjectType);
        if (type.IsFailure)
            return type;

        var ownershipId = RecordOwnership.IdFor(type.Value.Descriptor, subjectId);

        // The record is looked for only once the lock is held. A module deleting one holds the same lock until it commits,
        // so a record found here cannot be gone by the time its owner is saved.
        return await _treeScope.ChangeTree(
            o => o.Id == ownershipId,
            async tree =>
            {
                var subject = await _subjects.FindAssignable(subjectType, subjectId, cancellationToken);
                return subject.IsFailure
                    ? subject.ConvertFailure<Guid>()
                    : (await change(tree, subject.Value)).Map(() => subjectId);
            },
            cancellationToken);
    }

    /// <summary>Stages a record's first ownership to be saved.</summary>
    public void Add(RecordOwnership ownership) => _treeScope.DbContext.RecordOwnerships.Add(ownership);

    /// <summary>Fails when the record has a parent on the day, and so inherits its owner then.</summary>
    public static async Task<Result> CheckHasNoParent(IOwnershipSubjectType subjectType, Guid subjectId, LocalDate date, CancellationToken cancellationToken) =>
        (await subjectType.GetParentPeriods([subjectId], date, date, cancellationToken)).Count == 0
            ? Result.Success()
            : Result.Failure(RecordOwnershipErrors.HasParent);
}
