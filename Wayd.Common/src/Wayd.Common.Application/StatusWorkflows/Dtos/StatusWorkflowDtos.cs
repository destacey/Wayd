using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.Common.Application.StatusWorkflows.Dtos;

/// <summary>A workflow as it appears in the list.</summary>
public sealed record StatusWorkflowListDto
{
    /// <summary>The workflow's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The workflow's numeric key, unique across workflows.</summary>
    public required int Key { get; init; }

    /// <summary>The workflow's name.</summary>
    public required string Name { get; init; }

    /// <summary>What the workflow is for; null when none is given.</summary>
    public string? Description { get; init; }
    /// <summary>The kind of record this workflow governs.</summary>
    public required WorkflowOwnerNavigationDto Owner { get; init; }

    /// <summary>
    /// The workflow's lifecycle state: Draft, still being built and not assignable; Published, available to assign; or
    /// Archived, withdrawn from use.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    /// Whether the workflow is a platform-provided default. System workflows are read-only; clone one to change it.
    /// </summary>
    public required bool IsSystem { get; init; }

    /// <summary>Whether administrators author this workflow, or a sync keeps it from its source.</summary>
    public required WorkflowOwnership Ownership { get; init; }

    /// <summary>How many statuses a record can be given, leaving out those the source retired.</summary>
    public required int StatusCount { get; init; }

    /// <summary>Whether any scope currently uses this workflow. Archiving is refused while it does.</summary>
    public required bool IsAssigned { get; init; }
}

/// <summary>One status within a workflow.</summary>
public sealed record WorkflowStatusDto
{
    /// <summary>The status's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The status's name.</summary>
    public required string Name { get; init; }

    /// <summary>What the status means; null when none is given.</summary>
    public string? Description { get; init; }
    /// <summary>
    /// The rollup this status belongs to: the category's id, and its name as the workflow's owner type
    /// labels it.
    /// </summary>
    public required SimpleNavigationDto Category { get; init; }

    /// <summary>The well-known meaning, or zero for none.</summary>
    public required int Alias { get; init; }

    /// <summary>The alias in the module's vocabulary, or null when it carries none.</summary>
    public string? AliasName { get; init; }

    /// <summary>Position of the status within the workflow, for display.</summary>
    public required int Order { get; init; }

    /// <summary>The source's identifier for this status when its workflow is managed; null when owned.</summary>
    public string? ExternalKey { get; init; }

    /// <summary>
    /// Whether the source dropped this status. Records that hold it still show it, but no record can be
    /// given it again.
    /// </summary>
    public required bool IsRetired { get; init; }
}

/// <summary>A move a workflow allows, from one of its statuses to another.</summary>
public sealed record WorkflowTransitionDto
{
    /// <summary>The transition's own id, stable while the workflow keeps the move.</summary>
    public required Guid Id { get; init; }

    /// <summary>The status a record moves out of.</summary>
    public required Guid FromStatusId { get; init; }

    /// <summary>The status a record moves into.</summary>
    public required Guid ToStatusId { get; init; }

    /// <summary>
    /// What a record needs before making this move, in kind order. Empty when it needs nothing.
    /// </summary>
    public required IReadOnlyCollection<TransitionConditionKind> Conditions { get; init; }
}

/// <summary>
/// A move one of the owner type's actions makes — cut, release, withdraw — located in a workflow.
/// </summary>
public sealed record WorkflowMoveDto
{
    /// <summary>The status the move starts from.</summary>
    public required Guid FromStatusId { get; init; }

    /// <summary>The status the move ends in.</summary>
    public required Guid ToStatusId { get; init; }

    /// <summary>
    /// The actions that make the move, as the owner type names them. Usually one; more where the
    /// workflow's initial status carries an alias another action starts from.
    /// </summary>
    public required IReadOnlyCollection<string> Actions { get; init; }

    /// <summary>
    /// Whether a restricted workflow must allow the move. An optional one may be left out, and the
    /// action that makes it is then refused.
    /// </summary>
    public required bool IsRequired { get; init; }

    /// <summary>
    /// The conditions a transition along this move may carry: those the action can satisfy and something
    /// can check. Often none.
    /// </summary>
    public required IReadOnlyCollection<TransitionConditionKind> AcceptedConditions { get; init; }
}

/// <summary>A workflow with its statuses and what may currently be done to it.</summary>
public sealed record StatusWorkflowDetailsDto
{
    /// <summary>The workflow's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The workflow's numeric key, unique across workflows.</summary>
    public required int Key { get; init; }

    /// <summary>The workflow's name.</summary>
    public required string Name { get; init; }

    /// <summary>What the workflow is for; null when none is given.</summary>
    public string? Description { get; init; }

    /// <summary>The kind of record this workflow governs.</summary>
    public required WorkflowOwnerNavigationDto Owner { get; init; }

    /// <summary>
    /// The workflow's lifecycle state: Draft, still being built and not assignable; Published, available to assign; or
    /// Archived, withdrawn from use.
    /// </summary>
    public required string State { get; init; }

    /// <summary>
    /// Whether the workflow is a platform-provided default. System workflows are read-only; clone one to change it.
    /// </summary>
    public required bool IsSystem { get; init; }

    /// <summary>
    /// Whether administrators author this workflow, or a sync keeps it from its source. A managed
    /// workflow's statuses, categories included, follow the source; only their descriptions are edited here.
    /// </summary>
    public required WorkflowOwnership Ownership { get; init; }

    /// <summary>The source's identifier for this workflow when it is managed; null when owned.</summary>
    public string? ExternalKey { get; init; }

    /// <summary>Whether any scope currently uses this workflow. Archiving is refused while it does.</summary>
    public required bool IsAssigned { get; init; }

    /// <summary>Every status in display order, retired ones included and flagged.</summary>
    public required IReadOnlyCollection<WorkflowStatusDto> Statuses { get; init; }

    /// <summary>
    /// Whether records may move between any two statuses, or only along <c>transitions</c>.
    /// </summary>
    public required TransitionMode TransitionMode { get; init; }

    /// <summary>
    /// The moves this workflow allows, ordered by their from and then their to status's position.
    /// Enforced only when <c>transitionMode</c> is restricted.
    /// </summary>
    public required IReadOnlyCollection<WorkflowTransitionDto> Transitions { get; init; }

    /// <summary>
    /// The conditions a transition other than a declared move may carry: those a record checks
    /// itself, and those something is in place to evaluate. None when the owner type declares its moves,
    /// since no method makes such a transition. Attaching any other is refused.
    /// </summary>
    public required IReadOnlyCollection<TransitionConditionKind> AvailableConditions { get; init; }

    /// <summary>
    /// The moves this owner type's actions make, located in this workflow, in the order of their
    /// statuses. Empty when the owner type moves to any status it is given.
    /// </summary>
    /// <remarks>
    /// A restricted workflow must allow every required one before it can be published, so an editor
    /// shows those as fixed.
    /// </remarks>
    public required IReadOnlyCollection<WorkflowMoveDto> DeclaredMoves { get; init; }

    /// <summary>
    /// Whether this workflow's owner type can be restricted to its transitions. A restricted workflow for
    /// an owner type that cannot is refused at publish.
    /// </summary>
    public required bool SupportsRestrictedTransitions { get; init; }

    /// <summary>
    /// Why the transitions stop this workflow being published, one sentence per problem, each naming
    /// the status at fault. Empty when the workflow allows any move.
    /// </summary>
    public required IReadOnlyCollection<string> TransitionIssues { get; init; }

    /// <summary>
    /// The required aliases this workflow does not yet carry, named rather than numbered.
    /// </summary>
    /// <remarks>
    /// Resolved server-side because the numbers mean nothing to a reader: "needs a Released status"
    /// is actionable where "missing alias 3" is not.
    /// </remarks>
    public required IReadOnlyCollection<string> MissingRequiredAliases { get; init; }

    /// <summary>
    /// The categories this workflow's owner type requires that no status here belongs to yet.
    /// </summary>
    public required IReadOnlyCollection<StatusCategory> MissingRequiredCategories { get; init; }

    /// <summary>
    /// Every status whose alias belongs under a different category, one sentence each, naming the
    /// status. Publishing is refused until each is moved or loses its alias.
    /// </summary>
    public required IReadOnlyCollection<string> MisfiledAliases { get; init; }

    /// <summary>
    /// Whether the statuses may be restructured: on a draft owned workflow that is not a system one.
    /// </summary>
    /// <remarks>
    /// The read side mirrors the domain rule so the UI can disable rather than let a user discover the
    /// refusal by hitting it. The aggregate remains the authority.
    /// </remarks>
    public required bool CanEdit { get; init; }

    /// <summary>
    /// Whether a status's category and alias may be changed: on a draft owned workflow that is not a system
    /// one. A managed workflow's categories come from its source.
    /// </summary>
    public required bool CanReclassify { get; init; }

    /// <summary>
    /// Whether statuses may be renamed, re-described and reordered: on an owned workflow that is not a system or
    /// archived one, published included, since these change what people read rather than what records hold.
    /// </summary>
    public required bool CanRenameAndReorder { get; init; }

    /// <summary>
    /// Whether a status's description may be changed: on any workflow but a system or archived one, a managed
    /// one included, since a source supplies no descriptions.
    /// </summary>
    public required bool CanDescribe { get; init; }

    /// <summary>
    /// What a check found wrong that does not stop this workflow being used, one sentence each. Only a
    /// managed workflow has any: it syncs regardless, and administration flags it until they are fixed.
    /// </summary>
    public required IReadOnlyCollection<string> Warnings { get; init; }

    /// <summary>
    /// Whether the workflow can be published now: an editable draft with every required alias and category present, no
    /// misfiled alias and no transition issue.
    /// </summary>
    public required bool CanPublish { get; init; }

    /// <summary>
    /// Whether the workflow can be archived now: a published, owned, non-system workflow that no scope uses.
    /// </summary>
    public required bool CanArchive { get; init; }
}

/// <summary>
/// An owner type, as referenced from a workflow or an assignment.
/// </summary>
/// <remarks>
/// Its own shape rather than <c>NavigationDto</c> because an owner type is keyed by string — a
/// registered descriptor key like <c>product.product</c>, not a database id.
/// </remarks>
public sealed record WorkflowOwnerNavigationDto
{
    /// <summary>The owner type's registered key, such as product.product.</summary>
    public required string Key { get; init; }

    /// <summary>The owner type's display name.</summary>
    public required string Name { get; init; }
}

/// <summary>An owner type and the vocabulary its workflows are built from.</summary>
public sealed record WorkflowOwnerTypeDto
{
    /// <summary>The owner type's registered key, such as product.product.</summary>
    public required string Key { get; init; }

    /// <summary>The owner type's display name.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Every alias this owner type recognises.</summary>
    public required IReadOnlyCollection<WorkflowAliasDto> Aliases { get; init; }

    /// <summary>The aliases a workflow must carry before it can be published.</summary>
    public required IReadOnlyCollection<int> RequiredAliases { get; init; }

    /// <summary>The categories a workflow must have at least one status in before it can be published.</summary>
    public required IReadOnlyCollection<StatusCategory> RequiredCategories { get; init; }

    /// <summary>
    /// Whether this owner type's records come in record types that a workflow scheme can send to different
    /// workflows. When false, its scopes pick a workflow and administration shows no schemes.
    /// </summary>
    public bool HasRecordTypes { get; init; }

    /// <summary>Whether a workflow for this owner type may restrict which moves its records make.</summary>
    public required bool SupportsRestrictedTransitions { get; init; }

    /// <summary>
    /// What this owner type calls each category, one entry per category in category order. A category
    /// it declares no label for carries the category's own name.
    /// </summary>
    public required IReadOnlyCollection<StatusCategoryLabelDto> CategoryLabels { get; init; }
}

/// <summary>One category and what an owner type calls it.</summary>
public sealed record StatusCategoryLabelDto
{
    /// <summary>The category being named.</summary>
    public required StatusCategory Category { get; init; }

    /// <summary>What the owner type calls the category, or the category's own name when it declares none.</summary>
    public required string Label { get; init; }
}

/// <summary>A well-known meaning a status of one owner type can carry.</summary>
public sealed record WorkflowAliasDto
{
    /// <summary>The alias's numeric value, as statuses carry it in <c>alias</c>.</summary>
    public required int Value { get; init; }

    /// <summary>The alias's name, such as Released.</summary>
    public required string Name { get; init; }

    /// <summary>Whether a workflow must have a status carrying this alias before it can be published.</summary>
    public required bool IsRequired { get; init; }

    /// <summary>The only category a status carrying this alias may belong to.</summary>
    public required StatusCategory Category { get; init; }
}

/// <summary>Which workflow a scope's records currently use.</summary>
public sealed record WorkflowAssignmentDto
{
    /// <summary>The assignment's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The kind of record the assignment applies to.</summary>
    public required WorkflowOwnerNavigationDto Owner { get; init; }

    /// <summary>The scope this assignment covers; null for the organization-wide default.</summary>
    public Guid? ScopeId { get; init; }

    /// <summary>The workflow this scope's records follow by default: its scheme's default workflow.</summary>
    public required NavigationDto Workflow { get; init; }
}
