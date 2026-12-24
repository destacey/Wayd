using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership;

/// <summary>
/// Gives records of one kind their first owner while a module creates them, checked against the tree as it is under its
/// lock. Obtained from <see cref="IRecordOwnershipWriter.LoadForNewRecords"/>.
/// </summary>
/// <param name="tree">Every organization, with its parent periods.</param>
/// <param name="subjectType">The kind of record.</param>
/// <param name="add">Stages an ownership to be saved.</param>
/// <param name="actor">Who is creating the records, for the events.</param>
/// <param name="timestamp">The moment the events are stamped with.</param>
public sealed class NewRecordOwners(
    BusinessOrganizationTree tree, OwnershipSubjectTypeDescriptor subjectType, Action<RecordOwnership> add, EventActor actor, Instant timestamp)
{
    private readonly BusinessOrganizationTree _tree = tree;
    private readonly OwnershipSubjectTypeDescriptor _subjectType = subjectType;
    private readonly Action<RecordOwnership> _add = add;
    private readonly EventActor _actor = actor;
    private readonly Instant _timestamp = timestamp;
    private readonly Dictionary<string, Guid> _organizationIds =
        tree.Organizations.ToDictionary(o => o.Code.Value, o => o.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>The id of the business organization with the code, ignoring case and ended ones included; null when none has it.</summary>
    public Guid? FindOrganization(string code) => _organizationIds.TryGetValue(code.Trim(), out var id) ? id : null;

    /// <summary>
    /// Sets a new record's owner from a day, past or future, and stages it to be saved with the record. Fails when the
    /// organization is not in the tree from that day on. Naming the root stages nothing: it owns every record with no
    /// owner set.
    /// </summary>
    public Result Set(Guid subjectId, Guid organizationId, LocalDate startsOn) =>
        organizationId == _tree.Root.Id
            ? Result.Success()
            : RecordOwnership
                .Create(_tree, _subjectType, subjectId, organizationId, startsOn, lastDay: null, _actor, _timestamp)
                .Tap(_add);
}
