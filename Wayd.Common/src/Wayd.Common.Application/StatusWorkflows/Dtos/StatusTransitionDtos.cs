using System.ComponentModel.DataAnnotations;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Common.Application.StatusWorkflows.Dtos;

/// <summary>
/// The status a transition moved out of, as it was called at the time.
/// </summary>
/// <remarks>
/// Carries no alias: a transition freezes one only for the status moved into.
/// </remarks>
public sealed record FrozenStatusDto
{
    /// <summary>Id of the workflow status moved out of.</summary>
    [Required]
    public required Guid Id { get; init; }

    /// <summary>What the status was called when the change was made; a later rename does not alter it.</summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>The status's category when the change was made: Proposed, Active, Done or Removed.</summary>
    [Required]
    public required StatusCategory Category { get; init; }

    /// <summary>
    /// What the record's owner type calls the category — its own word for the bucket, or the category's
    /// name when it declares none. For display only; group and compare on the category.
    /// </summary>
    [Required]
    public required string CategoryLabel { get; init; }
}

/// <summary>
/// One status change from a record's history, as a reader needs it.
/// </summary>
/// <remarks>
/// Every name and category here is the one frozen onto the transition when it happened, not the
/// workflow's current shape — a status renamed since is still reported as what it was called at the
/// time. That is the whole point of the stored history, so this DTO never resolves a status to look up
/// a fresher name.
/// </remarks>
public sealed record StatusTransitionDto
{
    /// <summary>The status change's id.</summary>
    [Required]
    public required Guid Id { get; init; }

    /// <summary>
    /// Orders the history as it actually happened.
    /// </summary>
    /// <remarks>
    /// Exposed so a caller can order on it. <see cref="ChangedOn"/> cannot carry that alone: rows
    /// written in one save share an instant, which an import routinely produces.
    /// </remarks>
    [Required]
    public required int Sequence { get; init; }

    /// <summary>
    /// The status moved out of, or <c>null</c> when the record entered its initial status.
    /// </summary>
    /// <remarks>
    /// Not a <see cref="StatusNavigationDto"/>: the transition freezes an alias for the status moved
    /// into but not for the one moved out of, and <c>NoAlias</c> is a real value meaning "carries no
    /// well-known meaning" rather than "unknown". Filling one in here would report a status that had an
    /// alias as one that had none.
    /// </remarks>
    public FrozenStatusDto? FromStatus { get; init; }

    /// <summary>The status moved into.</summary>
    [Required]
    public required StatusNavigationDto ToStatus { get; init; }

    /// <summary>The workflow that governed this change.</summary>
    [Required]
    public required Guid WorkflowId { get; init; }

    /// <summary>The mechanism that made the change — a user, an import, a sync, the platform.</summary>
    [Required]
    public required SimpleNavigationDto ActorKind { get; init; }

    /// <summary>
    /// The person who made the change, or <c>null</c> when none can be named.
    /// </summary>
    /// <remarks>
    /// The employee rather than the account, because the employee is the person: it is what other
    /// records attribute to, and it is the only attribution an import can offer for someone who has no
    /// account here at all.
    /// <para>
    /// Null for the platform acting on its own behalf, a scheduled job nobody triggered, an anonymous
    /// request, or an account never linked to an employee. It does not by itself mean the system acted —
    /// <see cref="ChangedBySystem"/> answers that.
    /// </para>
    /// </remarks>
    public NavigationDto? ChangedBy { get; init; }

    /// <summary>
    /// The account behind the change, where there was one.
    /// </summary>
    /// <remarks>
    /// Kept alongside <see cref="ChangedBy"/> rather than replaced by it: the two can differ — an import
    /// names the person a row is about while carrying the operator who ran it — and an account with no
    /// employee link still needs attributing to something.
    /// </remarks>
    public UserNavigationDto? ChangedByUser { get; init; }

    /// <summary>
    /// Whether the platform made the change on its own behalf.
    /// </summary>
    /// <remarks>
    /// Resolved from the recorded account against the well-known system id, not from the absence of a
    /// name: a signed-in user whose account has since been removed also resolves to no name and must
    /// not be reported as the system.
    /// </remarks>
    [Required]
    public required bool ChangedBySystem { get; init; }

    /// <summary>When the change was made. Changes saved together share an instant; order on <c>sequence</c>.</summary>
    [Required]
    public required Instant ChangedOn { get; init; }

    /// <summary>Why the change was made, where a reason was recorded.</summary>
    public string? Reason { get; init; }
}
