using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// How one kind of record answers who may set the business organization that owns it, and what its parents were.
/// </summary>
/// <remarks>
/// The records and their hierarchy belong to the modules, so each module implements this once per subject type, in its own
/// Application project, and Infrastructure registers it with its descriptor. A record that only ever inherits its owner
/// needs one too, so the owner can be asked for.
/// <para>
/// <strong>Deliberately unmarked</strong>, like <c>IKpiSubjectType</c>: the marker scan registers a class only under its
/// first interface. Registration is explicit, and the implementation must be <c>public</c>, because Wolverine's generated
/// handlers construct it directly.
/// </para>
/// </remarks>
public interface IOwnershipSubjectType
{
    /// <summary>What this answers for.</summary>
    OwnershipSubjectTypeDescriptor Descriptor { get; }

    /// <summary>
    /// The record as its ownership sees it, or null when the caller cannot read it or it does not exist, which every
    /// caller reports as not found.
    /// </summary>
    /// <remarks>
    /// Answer by the record's own rule only. The permission to manage business organizations and a read-only token's limit
    /// are applied once, by <see cref="OwnershipSubjectResolver"/>.
    /// </remarks>
    Task<OwnershipSubjectAccess?> Resolve(Guid subjectId, CancellationToken cancellationToken);

    /// <summary>
    /// The direct parents the records had on any day from <paramref name="from"/> to <paramref name="to"/> inclusive, each
    /// with the days it was the parent. A record at the top of its hierarchy the whole time has none.
    /// </summary>
    /// <remarks>
    /// Asks nothing of the caller. Answer for all the records in one query: a report asks about many at once. A record has
    /// at most one parent on a day.
    /// </remarks>
    Task<IReadOnlyList<OwnershipParentPeriod>> GetParentPeriods(
        IReadOnlyCollection<Guid> subjectIds, LocalDate from, LocalDate to, CancellationToken cancellationToken);
}

/// <summary>One record as its ownership sees it.</summary>
/// <param name="Name">The record's name.</param>
/// <param name="CanAssign">Whether the caller may set its owner, which is whether they may update the record.</param>
public sealed record OwnershipSubjectAccess(string Name, bool CanAssign);

/// <summary>The days a record had another as its direct parent.</summary>
/// <param name="ChildId">The record beneath the parent.</param>
/// <param name="ParentSubjectType">The parent's registered subject type, which may be another kind of record.</param>
/// <param name="ParentId">The parent record's id.</param>
/// <param name="Start">The first day; null when the module does not date the parent, which counts as always.</param>
/// <param name="End">The last day, inclusive; null when it has no end.</param>
public sealed record OwnershipParentPeriod(
    Guid ChildId, OwnershipSubjectTypeDescriptor ParentSubjectType, Guid ParentId, LocalDate? Start, LocalDate? End);
