using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// Changes ownership on behalf of a module rather than a caller: for now, removing it from a record the module is
/// deleting.
/// </summary>
/// <remarks>
/// <para>
/// <strong>It checks no caller.</strong> The module deleting its record has already decided the caller may.
/// </para>
/// <para>
/// <strong>It never saves or commits.</strong> The removal is tracked on the shared context, so the caller's save writes it
/// with the deleted record, inside the unit of work this opens.
/// </para>
/// </remarks>
public interface IRecordOwnershipWriter
{
    /// <summary>
    /// Begins deleting records of one kind, removing every owner set for them, past and planned. An ownership has no
    /// foreign key to its record, so it would otherwise outlive it, and the organizations it names could not be ended
    /// without a successor, or ever deleted.
    /// </summary>
    /// <remarks>
    /// Call it even for records with no owner. The unit of work holds the business organization tree's lock, which keeps
    /// another request from giving a record an owner until the delete has committed.
    /// </remarks>
    /// <returns>The unit of work to delete the records in: save, then commit it. Disposing it uncommitted deletes nothing.</returns>
    /// <exception cref="ArgumentException">The subject type is not registered.</exception>
    /// <exception cref="InvalidOperationException">The context already has a transaction open.</exception>
    Task<IUnitOfWork> BeginRemoval(
        string subjectType, IReadOnlyCollection<Guid> subjectIds, EventActor actor, CancellationToken cancellationToken);
}
