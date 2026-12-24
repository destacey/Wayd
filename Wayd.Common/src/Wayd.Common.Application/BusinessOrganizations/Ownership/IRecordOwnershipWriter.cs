using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// Changes ownership on behalf of a module rather than a caller: giving a record the module is creating its first owner,
/// and removing it from one the module is deleting.
/// </summary>
/// <remarks>
/// <para>
/// <strong>It does not check that the caller may create or delete the record.</strong> The module has already decided
/// that. Giving a record an owner does check that they can view business organizations.
/// </para>
/// <para>
/// <strong>It never saves or commits.</strong> The change is tracked on the shared context, so the caller's save writes it
/// with the record, inside the unit of work this opens.
/// </para>
/// </remarks>
public interface IRecordOwnershipWriter
{
    /// <summary>
    /// Begins creating one record that has an owner from a day, past or future. Fails when the feature is off, the caller
    /// cannot view business organizations, or the organization is not in the tree from that day on.
    /// </summary>
    /// <returns>
    /// The unit of work to create the record in: add it, save, then commit. It holds the tree's lock, so the organization
    /// cannot end in between. Disposing it uncommitted saves nothing.
    /// </returns>
    /// <exception cref="ArgumentException">The subject type is not registered.</exception>
    /// <exception cref="InvalidOperationException">The context already has a transaction open.</exception>
    Task<Result<IUnitOfWork>> BeginCreation(
        string subjectType, Guid subjectId, Guid organizationId, LocalDate startsOn, EventActor actor, CancellationToken cancellationToken);

    /// <summary>
    /// Loads what giving many new records their first owner takes, for an import. Fails when the feature is off or the
    /// caller cannot view business organizations.
    /// </summary>
    /// <remarks>
    /// Opens nothing: the caller must already hold the tree's lock from
    /// <see cref="IBusinessOrganizationsDbContext.BeginBusinessOrganizationTreeChange"/>, and save before releasing it.
    /// </remarks>
    /// <exception cref="ArgumentException">The subject type is not registered.</exception>
    Task<Result<NewRecordOwners>> LoadForNewRecords(string subjectType, EventActor actor, CancellationToken cancellationToken);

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
