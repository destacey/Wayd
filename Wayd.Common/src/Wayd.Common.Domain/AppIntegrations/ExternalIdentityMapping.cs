using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Common.Extensions;

namespace Wayd.Common.Domain.AppIntegrations;

/// <summary>
/// Links a user in an external delivery system (an Azure DevOps identity, later a Jira account or
/// GitHub user) to a Wayd employee, so synced work can be attributed to a person.
///
/// This is the table <see cref="EmployeeEmail"/> defers to. Those rows are owned by the people
/// connector and reconciled away on every sync; an admin's mapping decision has to outlive that,
/// so it lives here and is keyed on the external system's own stable id rather than an address.
///
/// Keyed by outside system — <see cref="Connector"/>, <see cref="SystemId"/> and <see cref="ExternalId"/> —
/// because external ids are only unique within one system, and the same person can legitimately be a different
/// identity in two organizations. Never by connection: every connection to a system, side by side or one replacing
/// another, shares the decisions made about its people.
/// </summary>
public sealed class ExternalIdentityMapping : BaseAuditableEntity
{
    /// <summary>The longest <see cref="SystemId"/> the database holds, matching the outside system's own.</summary>
    public const int SystemIdMaxLength = 64;

    private ExternalIdentityMapping() { }

    private ExternalIdentityMapping(
        Connector connector,
        Guid connectionId,
        string? systemId,
        string externalId,
        string? email,
        string? displayName,
        string? handle,
        Guid? employeeId,
        ExternalIdentityMappingStatus status,
        Instant lastSeen)
    {
        Connector = connector;
        ConnectionId = connectionId;
        SystemId = systemId;
        ExternalId = externalId;
        Email = email;
        DisplayName = displayName;
        Handle = handle;
        EmployeeId = employeeId;
        Status = status;
        LastSeen = lastSeen;
    }

    /// <summary>The external system this identity belongs to.</summary>
    public Connector Connector { get; private init; }

    /// <summary>
    /// The connection that first surfaced this identity. Not part of the key: it is how a mapping recorded before its
    /// connection knew its system is found again until <see cref="AssignSystem"/> keys it.
    /// </summary>
    public Guid ConnectionId
    {
        get;
        private init => field = Guard.Against.Default(value, nameof(ConnectionId));
    }

    /// <summary>
    /// The outside system's own id, such as the Azure DevOps organization id. Null only on a mapping whose connection
    /// did not know its system when the mapping was recorded; set once, by <see cref="AssignSystem"/>, and never
    /// changed after.
    /// </summary>
    public string? SystemId
    {
        get;
        private set => field = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>
    /// The external system's stable identifier — an Azure DevOps identity GUID, a Jira accountId,
    /// a GitHub user id. Immutable: it is this row's identity.
    /// </summary>
    public string ExternalId
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(ExternalId)).Trim();
    } = null!;

    /// <summary>
    /// The address the external system last reported, when it reports one. Refreshed by sync and
    /// used only to seed an automatic match — never to identify the row.
    /// </summary>
    public string? Email { get; private set => field = value.NullIfWhiteSpacePlusTrim(); }

    /// <summary>Last-seen display name, for the admin mapping UI.</summary>
    public string? DisplayName { get; private set => field = value.NullIfWhiteSpacePlusTrim(); }

    /// <summary>
    /// Last-seen account handle. Shown when there is no email, which for some connectors is the
    /// normal case rather than the exception.
    /// </summary>
    public string? Handle { get; private set => field = value.NullIfWhiteSpacePlusTrim(); }

    /// <summary>The employee this identity resolves to, or null when unmapped or ignored.</summary>
    public Guid? EmployeeId { get; private set; }

    /// <summary>The employee this identity resolves to.</summary>
    public Employee? Employee { get; private set; }

    /// <summary>How this mapping was established. Gates whether a sync may revise it.</summary>
    public ExternalIdentityMappingStatus Status { get; private set; }

    /// <summary>
    /// When a sync last saw this identity on a work item. Drives ordering in the review queue so
    /// admins map the people who are actually active first.
    /// </summary>
    public Instant LastSeen { get; private set; }

    /// <summary>True when an admin has decided this row and a sync must leave it alone.</summary>
    public bool IsAdminDecided =>
        Status is ExternalIdentityMappingStatus.ManuallyMapped or ExternalIdentityMappingStatus.Ignored;

    /// <summary>Records an identity a sync encountered but could not resolve to an employee.</summary>
    public static ExternalIdentityMapping CreateUnmapped(
        ExternalIdentityScope scope,
        string externalId,
        string? email,
        string? displayName,
        string? handle,
        EventActor actor,
        Instant lastSeen) =>
        Created(new(Guard.Against.Null(scope).Connector, scope.ConnectionId, scope.SystemId, externalId, email, displayName, handle,
            null, ExternalIdentityMappingStatus.Unmapped, lastSeen), actor);

    /// <summary>Records an identity a sync resolved by matching its address to an employee.</summary>
    public static ExternalIdentityMapping CreateAutoMatched(
        ExternalIdentityScope scope,
        string externalId,
        string? email,
        string? displayName,
        string? handle,
        Guid employeeId,
        EventActor actor,
        Instant lastSeen) =>
        Created(new(Guard.Against.Null(scope).Connector, scope.ConnectionId, scope.SystemId, externalId, email, displayName, handle,
            Guard.Against.Default(employeeId, nameof(employeeId)),
            ExternalIdentityMappingStatus.AutoMatched, lastSeen), actor);

    private static ExternalIdentityMapping Created(ExternalIdentityMapping mapping, EventActor actor)
    {
        mapping.AddDomainEvent(new ExternalIdentityMappingCreatedEvent(
            mapping.Id, mapping.Connector, mapping.ConnectionId, mapping.EmployeeId, mapping.Status, actor, mapping.LastSeen));

        return mapping;
    }

    /// <summary>
    /// Refreshes what the external system reports about this identity, and re-points the employee
    /// when the sync inferred one.
    /// </summary>
    /// <remarks>
    /// An admin-decided row keeps its employee and status — only the descriptive fields and
    /// <see cref="LastSeen"/> move. That is the whole reason this table exists separately from
    /// <see cref="EmployeeEmail"/>, so the guard lives in the domain where a caller cannot skip it.
    /// <para>
    /// Every sync calls this for every identity it meets, so it raises only for what actually moved. A new
    /// <see cref="LastSeen"/> alone raises nothing: it is when the identity was last active, not a fact about it.
    /// </para>
    /// </remarks>
    public void RefreshFromSync(
        string? email,
        string? displayName,
        string? handle,
        Guid? autoMatchedEmployeeId,
        EventActor actor,
        Instant lastSeen)
    {
        // Compared after assignment, never against the arguments: the setters trim.
        var previousProfile = (Email, DisplayName, Handle);

        Email = email;
        DisplayName = displayName;
        Handle = handle;
        LastSeen = lastSeen;

        if ((Email, DisplayName, Handle) != previousProfile)
            AddDomainEvent(new ExternalIdentityMappingProfileChangedEvent(Id, actor, lastSeen));

        if (IsAdminDecided)
            return;

        var previousStatus = Status;
        var previousEmployeeId = EmployeeId;

        if (autoMatchedEmployeeId.HasValue)
        {
            if (previousStatus == ExternalIdentityMappingStatus.AutoMatched && previousEmployeeId == autoMatchedEmployeeId)
                return;

            EmployeeId = autoMatchedEmployeeId;
            Employee = null;
            Status = ExternalIdentityMappingStatus.AutoMatched;

            AddDomainEvent(new ExternalIdentityMappingAutoMatchedEvent(Id, previousStatus, previousEmployeeId, EmployeeId, actor, lastSeen));
        }
        else
        {
            if (previousStatus == ExternalIdentityMappingStatus.Unmapped)
                return;

            // The address stopped resolving (the employee left, or the people connector dropped
            // the address). Fall back to unmapped so it re-enters the review queue rather than
            // silently keeping a stale attribution.
            EmployeeId = null;
            Employee = null;
            Status = ExternalIdentityMappingStatus.Unmapped;

            AddDomainEvent(new ExternalIdentityMappingUnmatchedEvent(Id, previousStatus, previousEmployeeId, actor, lastSeen));
        }
    }

    /// <summary>
    /// Re-keys a row the seed migration created from an address onto the external system's real
    /// identity id, the first time a sync reports one for that address.
    /// </summary>
    /// <remarks>
    /// The migration that introduced this table had no identity ids to seed from — work items only
    /// ever stored the resolved employee — so it keyed its rows on the address the old matching
    /// resolved on. This is the one path allowed to change <see cref="ExternalId"/>, and only from
    /// such a placeholder: it refuses when the current key is not this row's own address, so a real
    /// identity id is never silently rewritten by another.
    /// </remarks>
    /// <returns>True when the row was adopted; false when it is not an adoptable placeholder.</returns>
    public bool TryAdoptExternalId(string externalId, EventActor actor, Instant timestamp)
    {
        if (string.IsNullOrWhiteSpace(externalId))
            return false;

        var candidate = externalId.Trim();
        if (string.Equals(ExternalId, candidate, StringComparison.Ordinal))
            return true;

        // A placeholder is a key equal to this row's own address. Anything else is a real identity.
        if (string.IsNullOrWhiteSpace(Email) || !string.Equals(ExternalId, Email, StringComparison.OrdinalIgnoreCase))
            return false;

        ExternalId = candidate;
        AddDomainEvent(new ExternalIdentityMappingRekeyedEvent(Id, actor, timestamp));

        return true;
    }

    /// <summary>
    /// Keys a mapping recorded before its connection knew its outside system by that system, so every connection to
    /// it shares the mapping.
    /// </summary>
    /// <remarks>
    /// Refuses a mapping already keyed by another system: a person in one organization is not the same identity in
    /// another, so a mapping never moves between systems.
    /// </remarks>
    public Result AssignSystem(string systemId, EventActor actor, Instant timestamp)
    {
        if (string.IsNullOrWhiteSpace(systemId))
            return Result.Failure("An outside system id is required to key an external identity mapping.");

        var candidate = systemId.Trim();
        if (SystemId is not null)
        {
            return string.Equals(SystemId, candidate, StringComparison.OrdinalIgnoreCase)
                ? Result.Success()
                : Result.Failure($"External identity mapping {Id} belongs to outside system '{SystemId}', not '{candidate}'.");
        }

        if (candidate.Length > SystemIdMaxLength)
            return Result.Failure($"The outside system's id '{candidate}' is longer than {SystemIdMaxLength} characters.");

        SystemId = candidate;
        AddDomainEvent(new ExternalIdentityMappingSystemAssignedEvent(Id, Connector, SystemId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that this mapping is removed in favour of <paramref name="kept"/>, which holds the same person in the
    /// same outside system. The caller removes this mapping in the same save.
    /// </summary>
    public Result MergeInto(ExternalIdentityMapping kept, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(kept);

        if (kept.Id == Id)
            return Result.Failure("An external identity mapping cannot be merged into itself.");

        if (kept.Connector != Connector || !string.Equals(kept.ExternalId, ExternalId, StringComparison.OrdinalIgnoreCase))
            return Result.Failure($"External identity mapping {Id} is not the same identity as mapping {kept.Id}.");

        if (SystemId is not null && kept.SystemId is not null && !string.Equals(kept.SystemId, SystemId, StringComparison.OrdinalIgnoreCase))
            return Result.Failure($"External identity mapping {Id} belongs to a different outside system than mapping {kept.Id}.");

        AddDomainEvent(new ExternalIdentityMappingMergedEvent(Id, kept.Id, Status, EmployeeId, kept.Status, kept.EmployeeId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Of several mappings of one person in one outside system, the one to keep: an admin's decision first, then the
    /// identity a sync saw most recently. Ties fall to the lowest id, so the choice never depends on load order.
    /// </summary>
    public static ExternalIdentityMapping ChooseKept(IReadOnlyCollection<ExternalIdentityMapping> duplicates)
    {
        Guard.Against.NullOrEmpty(duplicates);

        return duplicates
            .OrderByDescending(m => m.IsAdminDecided)
            .ThenByDescending(m => m.LastSeen)
            .ThenBy(m => m.Id)
            .First();
    }

    /// <summary>Points this identity at an employee by admin decision.</summary>
    public Result MapToEmployee(Guid employeeId, EventActor actor, Instant timestamp)
    {
        if (employeeId == Guid.Empty)
            return Result.Failure("An employee is required to map an external identity.");

        if (Status == ExternalIdentityMappingStatus.ManuallyMapped && EmployeeId == employeeId)
            return Result.Success();

        var previousStatus = Status;
        var previousEmployeeId = EmployeeId;

        EmployeeId = employeeId;
        Employee = null;
        Status = ExternalIdentityMappingStatus.ManuallyMapped;

        AddDomainEvent(new ExternalIdentityMappingMappedEvent(Id, previousStatus, previousEmployeeId, EmployeeId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Marks this identity as one that will never have an employee. Survives sync so it stays out
    /// of the review queue.
    /// </summary>
    public void Ignore(EventActor actor, Instant timestamp)
    {
        if (Status == ExternalIdentityMappingStatus.Ignored)
            return;

        var previousStatus = Status;
        var previousEmployeeId = EmployeeId;

        EmployeeId = null;
        Employee = null;
        Status = ExternalIdentityMappingStatus.Ignored;

        AddDomainEvent(new ExternalIdentityMappingIgnoredEvent(Id, previousStatus, previousEmployeeId, actor, timestamp));
    }

    /// <summary>
    /// Clears an admin decision, returning the row to the review queue. The next sync is free to
    /// auto-match it again.
    /// </summary>
    public void ClearDecision(EventActor actor, Instant timestamp)
    {
        if (Status == ExternalIdentityMappingStatus.Unmapped)
            return;

        var previousStatus = Status;
        var previousEmployeeId = EmployeeId;

        EmployeeId = null;
        Employee = null;
        Status = ExternalIdentityMappingStatus.Unmapped;

        AddDomainEvent(new ExternalIdentityMappingDecisionClearedEvent(Id, previousStatus, previousEmployeeId, actor, timestamp));
    }
}
