using Ardalis.GuardClauses;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// What a module declares about one kind of record a business organization can own: the key its ownership is stored
/// under, what to call it, and the aggregate type its activity is filed under.
/// </summary>
/// <remarks>
/// A module declares its descriptors as static readonly fields in its own domain project and registers them with
/// <see cref="OwnershipSubjectTypes"/>, as it does for KPIs. A record that only ever inherits its owner needs one too,
/// so the resolver can be asked about it. Who may set an owner, and what a record's parent was, are answered by the
/// module's subject type in its Application project.
/// <para>
/// Not a record: re-registering the same instance is harmless and a second instance under one key is a conflict, which
/// value equality would blur.
/// </para>
/// </remarks>
public sealed class OwnershipSubjectTypeDescriptor
{
    /// <summary>The longest key the <c>SubjectType</c> column holds.</summary>
    public const int KeyMaxLength = 64;

    /// <summary>The longest activity aggregate type the <c>SubjectAggregateType</c> column holds.</summary>
    public const int ActivityAggregateTypeMaxLength = 128;

    /// <param name="key">
    /// Stable identifier, persisted on every ownership, such as <c>organization.team</c>. <strong>Never change one after
    /// it ships</strong>: renaming it orphans every ownership that carries it.
    /// </param>
    /// <param name="displayName">What to call this kind of record in a heading or a message.</param>
    /// <param name="activityAggregateType">
    /// The aggregate type the record's own activity log entries are filed under, such as <c>Team</c>, so a change of
    /// owner is listed on the record. <strong>Never change it once shipped</strong>: it is stored on every ownership and
    /// entries already written are filed under it.
    /// </param>
    public OwnershipSubjectTypeDescriptor(string key, string displayName, string activityAggregateType)
    {
        Key = Guard.Against.NullOrWhiteSpace(key, nameof(key)).Trim();
        DisplayName = Guard.Against.NullOrWhiteSpace(displayName, nameof(displayName)).Trim();
        ActivityAggregateType = Guard.Against.NullOrWhiteSpace(activityAggregateType, nameof(activityAggregateType)).Trim();

        if (Key.Length > KeyMaxLength)
            throw new ArgumentException($"'{Key}' is longer than {KeyMaxLength} characters.", nameof(key));
        if (ActivityAggregateType.Length > ActivityAggregateTypeMaxLength)
            throw new ArgumentException($"'{ActivityAggregateType}' is longer than {ActivityAggregateTypeMaxLength} characters.", nameof(activityAggregateType));
    }

    /// <summary>Stable identifier persisted on every ownership. See the constructor for why it must never change.</summary>
    public string Key { get; }

    /// <summary>What to call this kind of record in a heading or a message.</summary>
    public string DisplayName { get; }

    /// <summary>The aggregate type the record's activity log entries are filed under.</summary>
    public string ActivityAggregateType { get; }
}
