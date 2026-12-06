using System.Linq.Expressions;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.WorkItems;

/// <summary>
/// Points the work attributed to an external identity at the employee its mapping currently names. Shared by the
/// repoint an admin's decision queues and by the syncs, which check after saving that a decision made while they ran
/// has not been overwritten by what they resolved before it.
/// </summary>
/// <remarks>
/// Repairs all three attributions the sync resolves — assignee, author, and last-modifier — and the assignee in the
/// work item history, so a mapping fixes the whole record rather than the half a user happens to look at first.
/// <para>
/// Set-based rather than loading aggregates: a single identity can own tens of thousands of work items, and every
/// column written here is a denormalized attribution pointer that carries no domain invariant of its own — the
/// invariant lives on the mapping row this is driven from.
/// </para>
/// <para>
/// Only items whose sync recorded an external identity id can be reached. Items synced before those columns existed
/// have no pointer, so a full sync has to run before a mapping can repoint them.
/// </para>
/// </remarks>
internal static class ExternalIdentityAttribution
{
    private const int LookupBatchSize = 1000;

    /// <summary>
    /// The employee each identity's mapping among <paramref name="inScope"/> names now, keyed without regard to case
    /// as the database compares external ids. An identity with no mapping is absent; one whose mapping names nobody
    /// maps to null.
    /// </summary>
    /// <remarks>
    /// Every mapping of an identity in scope is read, not one: until a sync merges them, each connection to a system
    /// can hold its own, and all of them point at the same work items. Where there are several, the one a merge would
    /// keep answers (<see cref="ExternalIdentityMappingKeying.Kept"/>), so duplicates that disagree resolve the way
    /// the sync resolves them.
    /// </remarks>
    public static async Task<Dictionary<string, Guid?>> CurrentEmployees(
        IWorkDbContext dbContext,
        Expression<Func<ExternalIdentityMapping, bool>> inScope,
        IEnumerable<string> externalIds,
        CancellationToken cancellationToken)
    {
        var mappings = new List<ExternalIdentityMapping>();
        var distinct = externalIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var batch in distinct.Chunk(LookupBatchSize))
        {
            mappings.AddRange(await dbContext.ExternalIdentityMappings
                .AsNoTracking()
                .Where(inScope)
                .Where(m => batch.Contains(m.ExternalId))
                .ToListAsync(cancellationToken));
        }

        return ExternalIdentityMappingKeying.Kept(mappings)
            .ToDictionary(m => m.ExternalId, m => m.EmployeeId, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Points every work item and history period attributed to <paramref name="externalId"/> at
    /// <paramref name="employeeId"/>, or clears them when it is null. Rows already pointing there are left alone, so
    /// running it again changes nothing.
    /// </summary>
    public static async Task<AttributionRepointCounts> Repoint(
        IWorkDbContext dbContext,
        string externalId,
        Guid? employeeId,
        CancellationToken cancellationToken)
    {
        // Each column is its own statement: they match different rows (one person may have created an item someone
        // else is assigned), and each column has its own index to seek on.
        var assigned = await dbContext.WorkItems
            .Where(wi => wi.ExtendedProps != null
                && wi.ExtendedProps.AssignedToExternalId == externalId
                && wi.AssignedToId != employeeId)
            .ExecuteUpdateAsync(s => s.SetProperty(wi => wi.AssignedToId, employeeId), cancellationToken);

        var created = await dbContext.WorkItems
            .Where(wi => wi.ExtendedProps != null
                && wi.ExtendedProps.CreatedByExternalId == externalId
                && wi.CreatedById != employeeId)
            .ExecuteUpdateAsync(s => s.SetProperty(wi => wi.CreatedById, employeeId), cancellationToken);

        var lastModified = await dbContext.WorkItems
            .Where(wi => wi.ExtendedProps != null
                && wi.ExtendedProps.LastModifiedByExternalId == externalId
                && wi.LastModifiedById != employeeId)
            .ExecuteUpdateAsync(s => s.SetProperty(wi => wi.LastModifiedById, employeeId), cancellationToken);

        // History periods resolve the assignee the same way, so a mapping corrects the past too.
        var history = await dbContext.WorkItemStateHistory
            .Where(h => h.AssignedToExternalId == externalId && h.AssignedToId != employeeId)
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.AssignedToId, employeeId), cancellationToken);

        return new AttributionRepointCounts(assigned, created, lastModified, history);
    }

    /// <summary>
    /// Repoints each identity whose mapping no longer names the employee a sync resolved it to, once that sync has
    /// saved. Returns how many identities had rows to change.
    /// </summary>
    /// <remarks>
    /// A sync resolves its identities before it writes its items, and an admin's decision, with the repoint it
    /// queues, can land in between: the sync then saves the employee it resolved over the one the repoint wrote.
    /// Checked after the save, any decision made before this read is applied here, and any made after it is applied
    /// by its own repoint, which then runs after every write of the sync. Run it only once the sync's writes are
    /// committed: a repoint cannot see rows another transaction has not committed, so a decision whose repoint ran
    /// in between would miss them.
    /// <para>
    /// Mappings are read in the scope the sync resolved in, so only a decision made since then differs. Read more
    /// widely, a person whose mappings in two systems disagree would differ on every sync.
    /// </para>
    /// </remarks>
    /// <param name="scope">The scope the sync resolved its identities in.</param>
    /// <param name="resolved">The employee the sync attributed each external identity to.</param>
    public static async Task<int> CatchUp(
        IWorkDbContext dbContext,
        ExternalIdentityScope scope,
        IReadOnlyDictionary<string, Guid?> resolved,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (resolved.Count == 0)
            return 0;

        var inScope = scope.Includes();
        var current = await CurrentEmployees(dbContext, inScope, resolved.Keys, cancellationToken);

        var repointed = 0;
        foreach (var (externalId, resolvedEmployeeId) in resolved)
        {
            if (!current.TryGetValue(externalId, out var employeeId) || employeeId == resolvedEmployeeId)
                continue;

            // Read again just before writing: this pass holds no lock on the identity, so a correction made since the
            // read above, whose repoint has already run, would otherwise be written over with the decision it replaced.
            var latest = await CurrentEmployees(dbContext, inScope, [externalId], cancellationToken);
            if (!latest.TryGetValue(externalId, out employeeId) || employeeId == resolvedEmployeeId)
                continue;

            // Usually zero: the decision's own repoint has already run after this sync's last write.
            var counts = await Repoint(dbContext, externalId, employeeId, cancellationToken);
            if (counts.Total == 0)
                continue;

            repointed++;

            logger.LogInformation(
                "Repointed {Connector} identity {ExternalId} to employee {EmployeeId} after its mapping changed during a sync: {AssignedCount} assigned, {CreatedCount} created, {LastModifiedCount} last-modified, {HistoryCount} history periods.",
                scope.Connector, externalId, employeeId, counts.Assigned, counts.Created, counts.LastModified, counts.History);
        }

        return repointed;
    }
}

/// <summary>How many rows a repoint changed, by attribution.</summary>
/// <param name="Assigned">Work items whose assignee changed.</param>
/// <param name="Created">Work items whose author changed.</param>
/// <param name="LastModified">Work items whose last modifier changed.</param>
/// <param name="History">History periods whose assignee changed.</param>
internal readonly record struct AttributionRepointCounts(int Assigned, int Created, int LastModified, int History)
{
    /// <summary>Every row changed.</summary>
    public int Total => Assigned + Created + LastModified + History;
}
