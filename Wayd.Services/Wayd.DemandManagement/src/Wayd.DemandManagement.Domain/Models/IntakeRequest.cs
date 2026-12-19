using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Enums.DemandManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Domain.Tagging;
using Wayd.DemandManagement.Domain.Models.Estimation;
using Wayd.DemandManagement.Domain.Models.Scoring;

namespace Wayd.DemandManagement.Domain.Models;

/// <summary>
/// One ask for delivery capacity — a business need, customer feedback, an idea, a regulatory or contractual
/// must-do — that is not yet a project or a work item, and may never become one. Shown as a Request.
/// </summary>
/// <remarks>
/// A request is the ask, not the response: it sits upstream of PPM and Work, and a project does not need
/// one. It is on exactly one desk from the moment it is created; moving it to another desk is an agent's
/// decision, never automatic (<see cref="Reroute"/>).
/// <para>
/// Every field belongs to a read tier (<c>IntakeRequestReadTier</c>), and every event to the tier of the
/// fields it carries, which is why the title and the details change through separate methods.
/// </para>
/// <para>
/// Its status comes from the review workflow governing its desk, the desk's own or the organization's
/// default. Rules bind to the status's category and alias (<see cref="IntakeRequestStatusAlias"/>), never
/// its name, so they follow whatever stages a desk's workflow has.
/// </para>
/// </remarks>
public sealed class IntakeRequest : StatusTrackedEntity, IHasIdAndKey
{
    private readonly List<IntakeRequestParticipant> _participants = [];
    private readonly List<IntakeRequestTagAssignment> _tags = [];
    private readonly List<IntakeRequestOutcome> _outcomes = [];
    private readonly List<IntakeRequestScore> _scores = [];

    private IntakeRequest() { }

    private IntakeRequest(
        string title,
        string description,
        string? expectedBenefits,
        Guid requesterId,
        Guid submittedById,
        Guid deskId,
        Guid? channelId,
        IntakeRequestNeedBy? needBy,
        IntakeRequestOrigin? origin)
    {
        Title = title;
        Description = description;
        ExpectedBenefits = expectedBenefits;
        RequesterId = Guard.Against.Default(requesterId, nameof(requesterId));
        SubmittedById = Guard.Against.Default(submittedById, nameof(submittedById));
        DeskId = Guard.Against.Default(deskId, nameof(deskId));
        ChannelId = channelId == Guid.Empty ? null : channelId;
        NeedBy = needBy;
        Origin = origin;
    }

    /// <summary>
    /// The request's number. Sequential across the whole install, not per desk, so moving a request to
    /// another desk never renumbers it.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// What is being asked for, in a line. Summary tier: on most desks everyone who can view requests reads
    /// it, and nothing sanitizes what a requester types.
    /// </summary>
    public string Title
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Title)).Trim();
    } = default!;

    /// <summary>
    /// The ask in full. Substance tier.
    /// </summary>
    public string Description
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Description)).Trim();
    } = default!;

    /// <summary>
    /// The requester's account of what gets better, and for whom, if the ask is delivered. Substance tier.
    /// </summary>
    /// <remarks>
    /// Named for <c>Project.ExpectedBenefits</c>, which a project created from the request starts from and
    /// which benefits are later checked against. Prose from the person asking, kept beside the agents'
    /// score rather than replaced by it: return, risk and cost of delay are rated by agents in scoring, and
    /// urgency is the need-by basis, so none of them is a field here. Optional, because a requester often
    /// cannot say yet and the review is where it gets shaped.
    /// </remarks>
    public string? ExpectedBenefits
    {
        get;
        private set => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// The employee the request is for. Summary tier.
    /// </summary>
    public Guid RequesterId { get; private init; }

    /// <summary>
    /// The employee who entered the request, who differs from the requester when it was submitted on their
    /// behalf. Substance tier.
    /// </summary>
    public Guid SubmittedById { get; private init; }

    /// <summary>
    /// The desk the request is reviewed on. Summary tier.
    /// </summary>
    public Guid DeskId { get; private set; }

    /// <summary>
    /// Where the request came from, or null when it was not recorded: the request was submitted to a desk that
    /// offers no channel. Summary tier.
    /// </summary>
    /// <remarks>
    /// A fact about where the ask came from, not about who reviews it, so moving the request to another desk
    /// keeps it even when the new desk does not offer it.
    /// </remarks>
    public Guid? ChannelId { get; private set; }

    /// <summary>
    /// When the request has to land, and why. Summary tier, reference included, because the parts change
    /// together.
    /// </summary>
    public IntakeRequestNeedBy? NeedBy { get; private set; }

    /// <summary>
    /// The upstream record the request arrived from, when it did not start in Wayd. Substance tier, because
    /// its link can point somewhere confidential.
    /// </summary>
    public IntakeRequestOrigin? Origin { get; private init; }

    /// <summary>
    /// The member of the request's desk who owns it, when one is assigned. Ownership, never an approver.
    /// Summary tier.
    /// </summary>
    public Guid? AssigneeId { get; private set; }

    /// <summary>
    /// The people given access to the request beyond its requester and submitter. Substance tier.
    /// </summary>
    public IReadOnlyCollection<IntakeRequestParticipant> Participants => _participants.AsReadOnly();

    /// <summary>
    /// The reviewers' filing of the request, across every tag category. Summary tier: a filing aid nobody can
    /// slice by finds nothing, so it is shown wherever the title is.
    /// </summary>
    public IReadOnlyCollection<IntakeRequestTagAssignment> Tags => _tags.AsReadOnly();

    /// <summary>
    /// What the request became: the projects that deliver it. Summary tier, because what a
    /// request became is part of where it stands.
    /// </summary>
    public IReadOnlyCollection<IntakeRequestOutcome> Outcomes => _outcomes.AsReadOnly();

    /// <summary>
    /// Why the request is in its current status, as the requester reads it: the desk's reason for declining,
    /// deferring, marking a duplicate or fulfilling it, or the requester's note on withdrawing. Substance tier.
    /// </summary>
    /// <remarks>
    /// The same text is frozen on the status transition, which keeps every earlier reason; this holds the
    /// current one so the request can show it without reading its history. Cleared by the next move.
    /// </remarks>
    public string? StatusReason
    {
        get;
        private set => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// The request this one is a duplicate of, while its status means Duplicate. Summary tier, and shown only to
    /// a reader who can see that request.
    /// </summary>
    public Guid? DuplicateOfId { get; private set; }

    /// <summary>
    /// Every score the request has been given, each a frozen snapshot. Substance tier.
    /// </summary>
    public IReadOnlyCollection<IntakeRequestScore> Scores => _scores.AsReadOnly();

    /// <summary>
    /// The latest score, or null when the request has never been scored. Substance tier.
    /// </summary>
    public IntakeRequestScoreSummary? CurrentScore { get; private set; }

    /// <summary>
    /// How big the ask is, on its desk's estimation scale, or null when the desk team has not estimated it.
    /// Substance tier, like the score.
    /// </summary>
    public IntakeRequestEstimate? Estimate { get; private set; }

    /// <summary>
    /// The card a planning poker round settled on in place of an estimate, such as <c>?</c> for a request that
    /// needs clarifying or <c>∞</c> for one that needs splitting, or null. Substance tier, like the estimate.
    /// </summary>
    /// <remarks>
    /// Held only while <see cref="Estimate"/> is null: publishing the round cleared the estimate, and any later
    /// change to the estimate clears the card.
    /// </remarks>
    public string? EstimateCard { get; private set; }

    /// <inheritdoc/>
    public override string StatusOwnerType => DemandManagementWorkflowOwners.IntakeRequest.Key;

    /// <summary>
    /// The well-known meaning of the request's status, or <see cref="IntakeRequestStatusAlias.None"/> for a
    /// review stage a company added.
    /// </summary>
    public IntakeRequestStatusAlias StatusAlias => (IntakeRequestStatusAlias)StatusAliasValue;

    /// <summary>
    /// Whether the request has ever left the status it was submitted in, by any route: a status change, a
    /// move to a desk that changed its status, or a switch to another workflow.
    /// </summary>
    /// <remarks>
    /// Once it has, it is part of the record of a review, which is why it can no longer be deleted.
    /// </remarks>
    public bool HasLeftItsInitialStatus => StatusTransitionCount > 1;

    /// <summary>
    /// Whether the employee is one of the request's own people: its requester, its submitter, or a
    /// participant. Needs <see cref="Participants"/> loaded.
    /// </summary>
    public bool IsOwnPerson(Guid employeeId) =>
        RequesterId == employeeId || SubmittedById == employeeId || _participants.Any(p => p.EmployeeId == employeeId);

    /// <summary>
    /// Whether the editor may change the request's details as it stands.
    /// </summary>
    /// <remarks>
    /// Proposed: the requester and the desk's agents. Active: the desk's agents. Done and Removed: nobody,
    /// until it is moved back to an open status.
    /// </remarks>
    public bool CanEdit(IntakeRequestEditor editor) => StatusCategory switch
    {
        StatusCategory.Proposed => editor.IsDeskAgent || editor.EmployeeId == RequesterId,
        StatusCategory.Active => editor.IsDeskAgent,
        _ => false,
    };

    /// <summary>
    /// Changes the title.
    /// </summary>
    public Result Retitle(string title, IntakeRequestEditor editor, Instant timestamp)
    {
        if (EditRefusal(editor) is { } refusal)
            return refusal;

        var fromTitle = Title;
        Title = title;

        if (Title == fromTitle)
            return Result.Success();

        var toTitle = Title;
        RaiseWhenKeyed(() => new IntakeRequestRetitledEvent(Id, Key, fromTitle, toTitle, editor.Actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Changes the description and expected benefits.
    /// </summary>
    public Result UpdateDetails(string description, string? expectedBenefits, IntakeRequestEditor editor, Instant timestamp)
    {
        if (EditRefusal(editor) is { } refusal)
            return refusal;

        var previousDescription = Description;
        var previousExpectedBenefits = ExpectedBenefits;

        Description = description;
        ExpectedBenefits = expectedBenefits;

        if (Description == previousDescription && ExpectedBenefits == previousExpectedBenefits)
            return Result.Success();

        var currentDescription = Description;
        var currentExpectedBenefits = ExpectedBenefits;
        RaiseWhenKeyed(() => new IntakeRequestDetailsUpdatedEvent(Id, Key, currentDescription, currentExpectedBenefits,
            previousDescription, previousExpectedBenefits, editor.Actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Sets, changes or clears the need-by. The date, basis and reference change together, and clearing the
    /// date clears them all.
    /// </summary>
    public Result ChangeNeedBy(IntakeRequestNeedBy? needBy, IntakeRequestEditor editor, Instant timestamp)
    {
        if (EditRefusal(editor) is { } refusal)
            return refusal;

        if (needBy == NeedBy)
            return Result.Success();

        var from = NeedBy?.ToDetails();
        NeedBy = needBy;
        var to = NeedBy?.ToDetails();

        RaiseWhenKeyed(() => new IntakeRequestNeedByChangedEvent(Id, Key, from, to, editor.Actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Gives the request a different channel, or clears it with null, as an edit in Wayd. Needs
    /// <paramref name="desk"/>'s <see cref="IntakeDesk.Channels"/> loaded.
    /// </summary>
    /// <remarks>
    /// The channel must be one the request's desk offers, or the one it already has, which it keeps even after
    /// moving to a desk that does not offer it. Clearing is allowed only while the desk offers no channel:
    /// otherwise a recorded channel can be changed but not removed.
    /// </remarks>
    /// <param name="desk">The request's desk.</param>
    /// <param name="companyChannels">The company's channels, from which the desk's offered ones are read.</param>
    public Result ChangeChannel(IntakeChannel? channel, IntakeDesk desk, IEnumerable<IntakeChannel> companyChannels,
        IntakeRequestEditor editor, Instant timestamp)
    {
        Guard.Against.Null(desk);
        if (desk.Id != DeskId)
            throw new ArgumentException("The desk must be the request's own.", nameof(desk));

        if (EditRefusal(editor) is { } refusal)
            return refusal;

        var toChannelId = channel?.Id;
        if (toChannelId == ChannelId)
            return Result.Success();

        if (channel is null)
        {
            if (desk.OfferedFrom(companyChannels).Any())
                return Result.Failure(ChannelRequiredError);
        }
        else if (!desk.Offers(channel))
        {
            return Result.Failure(ChannelNotOfferedError);
        }

        var fromChannelId = ChannelId;
        ChannelId = toChannelId;

        RaiseWhenKeyed(() => new IntakeRequestChannelChangedEventV2(Id, Key, fromChannelId, toChannelId, editor.Actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// The failure for a channel the request's desk does not offer.
    /// </summary>
    public const string ChannelNotOfferedError = "Choose a channel this desk offers.";

    /// <summary>
    /// The failure for no channel, on a desk that offers channels.
    /// </summary>
    public const string ChannelRequiredError = "Choose where this request came from.";

    /// <summary>
    /// Gives the request a different assignee, or unassigns it with null.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, and the assignee must be a member of it; the caller checks both,
    /// because who works a desk is not something the request knows.
    /// </remarks>
    public Result ChangeAssignee(Guid? assigneeId, EventActor actor, Instant timestamp)
    {
        var toAssigneeId = assigneeId == Guid.Empty ? null : assigneeId;
        if (toAssigneeId == AssigneeId)
            return Result.Success();

        var fromAssigneeId = AssigneeId;
        AssigneeId = toAssigneeId;

        RaiseWhenKeyed(() => new IntakeRequestAssigneeChangedEvent(Id, Key, fromAssigneeId, toAssigneeId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Whether the request is still open — Proposed or Active — which is when it can be moved to another desk.
    /// </summary>
    public bool IsOpen => StatusCategory is StatusCategory.Proposed or StatusCategory.Active;

    /// <summary>
    /// Moves the request to another desk, arriving in <paramref name="arrival"/>. Needs <paramref name="to"/>'s
    /// <see cref="IntakeDesk.Members"/> loaded.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the current desk, which the caller checks; the destination need not be a desk they
    /// work. Refused for a closed request, and for a destination closed to new requests. A move to a less
    /// private desk publishes words written expecting privacy, so it is refused unless the mover confirmed it;
    /// a move to a more private desk is silent. An assignee who is not a member of the destination is
    /// unassigned in the same move, because an assignee is always a member of the request's desk, and an estimate on a
    /// version the destination does not pin is cleared, because a size from another desk's scale says nothing beside
    /// the destination's own estimates. A card held in an estimate's place is cleared too.
    /// <para>
    /// The request arrives in a status of the destination's workflow, which the mover chooses: an open one
    /// needing no reason, since what to decide about it is the new desk's call. When the destination follows a
    /// different workflow the move is recorded as a switch onto it.
    /// </para>
    /// </remarks>
    /// <param name="arrival">A status of the workflow governing <paramref name="to"/>, resolved by the caller.</param>
    public Result Reroute(IntakeDesk from, IntakeDesk to, StatusRef arrival, bool widerVisibilityConfirmed, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(from);
        Guard.Against.Null(to);
        Guard.Against.Null(arrival);
        if (from.Id != DeskId)
            throw new ArgumentException("The desk the request is moving from must be its current desk.", nameof(from));

        if (to.Id == DeskId)
            return Result.Failure("The request is already on this desk.");

        if (!IsOpen)
            return Result.Failure("A closed request cannot be moved to another desk.");

        if (!to.IsOpen)
            return Result.Failure("This desk is not accepting new requests.");

        if (!CanArriveIn(arrival.Category))
            return Result.Failure(ArrivalStatusNotOpenError);

        if (to.Visibility.IsLessPrivateThan(from.Visibility) && !widerVisibilityConfirmed)
            return Result.Failure(WiderVisibilityNotConfirmedError);

        // The status moves first: it is the only step that can still refuse, and it refuses before changing
        // anything.
        if (arrival.WorkflowId != StatusWorkflowId)
        {
            var switched = SwitchWorkflowTo(arrival, actor, timestamp);
            if (switched.IsFailure)
                return switched;
            StatusReason = null;
            DuplicateOfId = null;
        }
        else if (arrival.StatusId != StatusId)
        {
            var moved = MoveToStatus(arrival, reason: null, duplicateOfId: null, actor, timestamp);
            if (moved.IsFailure)
                return moved;
        }

        DeskId = to.Id;
        RaiseWhenKeyed(() => new IntakeRequestReroutedEvent(Id, Key, from.Id, to.Id, from.Visibility, to.Visibility, actor, timestamp));

        // A size from another desk's scale says nothing beside the destination's own estimates, and a card is
        // what a session of the desk it left settled on.
        if ((Estimate is { } estimate && estimate.ScaleVersionId != to.EstimationScaleVersionId) || EstimateCard is not null)
            SetEstimate(null, IntakeRequestEstimateSource.Rerouted, actor, timestamp);

        if (AssigneeId is { } assigneeId && to.RoleOf(assigneeId) is null)
            ChangeAssignee(null, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// The failure for moving a request to another desk into a status it cannot arrive in.
    /// </summary>
    public const string ArrivalStatusNotOpenError =
        "A request arrives on another desk in an open status that needs no reason.";

    /// <summary>
    /// Whether a request moved to another desk may arrive in a status: an open one, which needs no reason.
    /// </summary>
    /// <remarks>
    /// Withdrawn and Duplicate are never open, since the intake request owner type ties both to the Removed
    /// category and the workflow editor refuses any other pairing.
    /// </remarks>
    public static bool CanArriveIn(StatusCategory category) =>
        category is StatusCategory.Proposed or StatusCategory.Active;

    /// <summary>
    /// Moves the request onto the workflow its desk is changing to, into the status the remap sends its own
    /// status to. Needs <see cref="Outcomes"/> loaded.
    /// </summary>
    /// <remarks>
    /// Exempt from the target workflow's transitions, like any workflow migration, but not from what a status
    /// means for a request: a request lands in a Duplicate status only while it names the request it duplicates,
    /// and in a status needing a reason (<see cref="NeedsReason"/>) only while it has one. The reason and the
    /// surviving request are kept while they still describe the status it lands in, and cleared otherwise. A
    /// request already on the target workflow is left as it is, so an interrupted migration can be repeated.
    /// </remarks>
    public Result FollowWorkflowChange(StatusRemap remap, EventActor actor, Instant timestamp)
    {
        var allowed = CanFollowWorkflowChange(remap);
        if (allowed.IsFailure)
            return allowed;

        var switched = SwitchWorkflow(remap, actor, timestamp);
        if (switched.IsFailure)
            return switched;

        if (StatusAlias != IntakeRequestStatusAlias.Duplicate)
            DuplicateOfId = null;
        if (IsOpen)
            StatusReason = null;

        return Result.Success();
    }

    /// <summary>
    /// Whether <see cref="FollowWorkflowChange"/> would accept the status the remap sends this request to,
    /// without changing anything, so a migration can name every refused request before moving any. Needs
    /// <see cref="Outcomes"/> loaded.
    /// </summary>
    public Result CanFollowWorkflowChange(StatusRemap remap)
    {
        Guard.Against.Null(remap);

        if (remap.For(StatusId) is not { } target)
            return Result.Success();

        var alias = (IntakeRequestStatusAlias)target.Alias;
        if (alias == IntakeRequestStatusAlias.Duplicate && DuplicateOfId is null)
            return Result.Failure(
                $"Request {Key} would move to '{target.Name}', which is only for a duplicate. Choose another status for '{StatusName}'.");

        if (NeedsReason(target.Category, alias, _outcomes.Count > 0) && StatusReason is null)
            return Result.Failure(
                $"Request {Key} would move to '{target.Name}', which needs a reason it does not have. Choose another status for '{StatusName}'.");

        return Result.Success();
    }

    /// <summary>
    /// Whether moving a request into a status needs a reason the requester can read: closing it in any Removed
    /// status but Withdrawn, and finishing it with no outcome.
    /// </summary>
    /// <remarks>
    /// Keyed on the category rather than on meanings, so a company's own "Won't do" or finishing status needs
    /// one too. Withdrawn is the requester's own decision and keeps its optional note. A request finished with
    /// no outcome to show for it has to say why; one with an outcome points at what delivered it.
    /// </remarks>
    /// <param name="hasOutcomes">Whether the request has at least one outcome.</param>
    public static bool NeedsReason(StatusCategory category, IntakeRequestStatusAlias alias, bool hasOutcomes) =>
        (category == StatusCategory.Done && !hasOutcomes)
        || (category == StatusCategory.Removed && alias != IntakeRequestStatusAlias.Withdrawn);

    /// <summary>
    /// Moves the request to another status of its desk's workflow: an agent's decision. Needs the surviving
    /// request for a status meaning Duplicate, and a reason where <see cref="NeedsReason"/> says so. Needs
    /// <see cref="Outcomes"/> loaded.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, which the caller checks. Withdrawn is not offered: only the
    /// requester withdraws (<see cref="Withdraw"/>). A request already in the status succeeds without a change,
    /// unless it is a duplicate being pointed at a different surviving request.
    /// </remarks>
    /// <param name="status">A status of the workflow governing the request's desk, resolved by the caller.</param>
    /// <param name="survivor">For a status meaning Duplicate, the request this one gives way to; otherwise null.</param>
    public Result ChangeStatus(StatusRef status, string? reason, IntakeRequest? survivor, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(status);

        var alias = (IntakeRequestStatusAlias)status.Alias;
        if (alias == IntakeRequestStatusAlias.Withdrawn)
            return Result.Failure("Only the requester can withdraw a request.");

        Guid? duplicateOfId = null;
        if (alias == IntakeRequestStatusAlias.Duplicate)
        {
            if (survivor is null)
                return Result.Failure("Name the request this one duplicates.");
            if (survivor.Id == Id)
                return Result.Failure("A request cannot be a duplicate of itself.");
            if (survivor.StatusAlias == IntakeRequestStatusAlias.Duplicate)
                return Result.Failure("That request is itself a duplicate. Name the request it gives way to instead.");
            duplicateOfId = survivor.Id;
        }
        else if (survivor is not null)
        {
            return Result.Failure("Only a duplicate names a surviving request.");
        }

        if (status.StatusId == StatusId && duplicateOfId == DuplicateOfId)
            return Result.Success();

        return MoveToStatus(status, reason, duplicateOfId, actor, timestamp);
    }

    /// <summary>
    /// Withdraws the request: its requester no longer needs it.
    /// </summary>
    /// <remarks>
    /// Only the requester may, and only while the request is open; the submitter entered it for them and
    /// cannot drop it on their behalf. An agent reopens a withdrawn request by changing its status.
    /// </remarks>
    /// <param name="withdrawn">The status meaning Withdrawn in the workflow governing the request's desk.</param>
    /// <param name="note">Why, if the requester says; the desk reads it.</param>
    public Result Withdraw(Guid employeeId, StatusRef withdrawn, string? note, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(withdrawn);
        if (withdrawn.Alias != (int)IntakeRequestStatusAlias.Withdrawn)
            throw new ArgumentException("A request is withdrawn into the status meaning Withdrawn.", nameof(withdrawn));
        RequireOwnWorkflow(withdrawn);

        if (employeeId != RequesterId)
            return Result.Failure("Only the requester can withdraw their request.");

        if (!IsOpen)
            return Result.Failure("Only an open request can be withdrawn.");

        var fromStatusId = StatusId;
        var fromCategory = StatusCategory;
        var fromAlias = StatusAlias;

        var applied = ApplyStatus(withdrawn, actor, timestamp, note);
        if (applied.IsFailure)
            return applied;

        StatusReason = note;
        DuplicateOfId = null;

        var toStatusId = StatusId;
        var toCategory = StatusCategory;
        RaiseWhenKeyed(() => new IntakeRequestWithdrawnEvent(Id, Key, fromStatusId, fromCategory, fromAlias,
            toStatusId, toCategory, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Applies a status of the request's own workflow, recording the reason and the surviving request, and
    /// raises the change. Refuses before changing anything.
    /// </summary>
    private Result MoveToStatus(StatusRef status, string? reason, Guid? duplicateOfId, EventActor actor, Instant timestamp)
    {
        RequireOwnWorkflow(status);

        var alias = (IntakeRequestStatusAlias)status.Alias;
        if (NeedsReason(status.Category, alias, _outcomes.Count > 0) && string.IsNullOrWhiteSpace(reason))
            return Result.Failure($"Moving this request to '{status.Name}' needs a reason the requester can read.");

        var fromStatusId = StatusId;
        var fromCategory = StatusCategory;
        var fromAlias = StatusAlias;
        var fromDuplicateOfId = DuplicateOfId;

        var applied = ApplyStatus(status, actor, timestamp, reason);
        if (applied.IsFailure)
            return applied;

        StatusReason = reason;
        DuplicateOfId = duplicateOfId;

        var toStatusId = StatusId;
        var toCategory = StatusCategory;
        var toAlias = StatusAlias;
        var toDuplicateOfId = DuplicateOfId;
        RaiseWhenKeyed(() => new IntakeRequestStatusChangedEvent(Id, Key, fromStatusId, fromCategory, fromAlias,
            toStatusId, toCategory, toAlias, fromDuplicateOfId, toDuplicateOfId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// The failure for a move to a less private desk the mover did not confirm.
    /// </summary>
    public const string WiderVisibilityNotConfirmedError =
        "Moving this request to a less private desk makes it visible to more people. Confirm the move to continue.";

    /// <summary>
    /// Gives an employee access to the request as a participant. Needs <see cref="Participants"/> loaded.
    /// </summary>
    /// <remarks>
    /// Who may add whom depends on the desk — participation accrues on open desks and is granted on private
    /// ones — so the caller decides that; the request refuses only what is never meaningful.
    /// </remarks>
    public Result AddParticipant(Guid employeeId, Guid? addedById, EventActor actor, Instant timestamp)
    {
        Guard.Against.Default(employeeId, nameof(employeeId));

        if (employeeId == RequesterId || employeeId == SubmittedById)
            return Result.Failure("The requester and the submitter already have the request.");

        if (_participants.Any(p => p.EmployeeId == employeeId))
            return Result.Failure("This employee is already a participant.");

        _participants.Add(new IntakeRequestParticipant(Id, employeeId, addedById, timestamp));

        var participantIds = ParticipantIds();
        RaiseWhenKeyed(() => new IntakeRequestParticipantAddedEvent(Id, Key, employeeId, participantIds, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Removes a participant's access. Needs <see cref="Participants"/> loaded.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, which the caller checks. Forward-only: they have already read
    /// what they read.
    /// </remarks>
    public Result RemoveParticipant(Guid employeeId, EventActor actor, Instant timestamp)
    {
        var participant = _participants.FirstOrDefault(p => p.EmployeeId == employeeId);
        if (participant is null)
            return Result.Failure("This employee is not a participant.");

        _participants.Remove(participant);

        var participantIds = ParticipantIds();
        RaiseWhenKeyed(() => new IntakeRequestParticipantRemovedEvent(Id, Key, employeeId, participantIds, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that the request became a project or work item. Needs <see cref="Outcomes"/> loaded.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, and a target that exists; the caller checks both, since the
    /// request knows neither who works its desk nor what exists in PPM or Work. Allowed only while
    /// the request is accepted (Active): before that nothing has been decided, and once it is closed the
    /// record of what it became is settled until it is reopened. Recording existing project scope says what
    /// the project absorbed, because the project's own definition is not changed: by naming the project's
    /// deliverables that meet the request, by a note, or both. Deliverables are the preferred form, since they
    /// say when the request is met; a note alone covers scope the project has not yet planned as deliverables.
    /// The caller checks the deliverables are that project's, and mapping them changes nothing on the project.
    /// </remarks>
    /// <param name="targetId">The project or work item, by its id in its own module.</param>
    /// <param name="deliverableIds">For existing project scope, deliverables of the project; otherwise empty.</param>
    /// <param name="addedById">The employee recording it.</param>
    public Result AddOutcome(IntakeRequestOutcomeKind kind, Guid targetId, string? note, IReadOnlyCollection<Guid> deliverableIds,
        Guid addedById, EventActor actor, Instant timestamp)
    {
        if (StatusCategory != StatusCategory.Active)
            return Result.Failure(OutcomeNeedsAcceptedRequestError);

        return RecordOutcome(kind, targetId, note, deliverableIds, addedById, actor, timestamp);
    }

    /// <summary>
    /// Records an outcome the request had in the system it is imported from. Needs <see cref="Outcomes"/> loaded.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="AddOutcome"/>, allowed whatever the request's status: an import records history, and a
    /// request imported already fulfilled became what its outcomes say. Everything else an outcome needs still
    /// holds, and the caller checks the target and its deliverables exist, as for an agent's.
    /// </remarks>
    /// <param name="deliverableIds">For existing project scope, deliverables of the project; otherwise empty.</param>
    /// <param name="addedById">The employee who recorded the outcome there.</param>
    public Result ImportOutcome(IntakeRequestOutcomeKind kind, Guid targetId, string? note, IReadOnlyCollection<Guid> deliverableIds,
        Guid addedById, EventActor actor, Instant timestamp) =>
        RecordOutcome(kind, targetId, note, deliverableIds, addedById, actor, timestamp);

    /// <summary>
    /// Changes the deliverables an existing project scope outcome is mapped to: those whose acceptance the request
    /// waits for. Needs <see cref="Outcomes"/> loaded with their <see cref="IntakeRequestOutcome.Deliverables"/>.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, and deliverables of the outcome's project; the caller checks both.
    /// Allowed only while the request is accepted, as changing its outcomes is. A descoped deliverable stays mapped
    /// until an agent takes it off, so the request shows what was dropped. An outcome recorded without a note keeps
    /// at least one deliverable, since they are all that says what the project absorbed.
    /// </remarks>
    /// <param name="targetId">The project the outcome points at.</param>
    /// <param name="deliverableIds">Every deliverable the outcome is to be mapped to; empty clears the mapping.</param>
    public Result SetOutcomeDeliverables(Guid targetId, IReadOnlyCollection<Guid> deliverableIds, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(deliverableIds);

        if (StatusCategory != StatusCategory.Active)
            return Result.Failure(OutcomeNeedsAcceptedRequestError);

        var outcome = _outcomes.FirstOrDefault(o => o.TargetId == targetId);
        if (outcome is null)
            return Result.Failure(OutcomeNotFoundError);

        if (outcome.Kind != IntakeRequestOutcomeKind.ExistingProjectScope && deliverableIds.Count > 0)
            return Result.Failure(DeliverablesNeedExistingProjectScopeError);

        if (outcome.Kind == IntakeRequestOutcomeKind.ExistingProjectScope && outcome.Note is null && deliverableIds.Count == 0)
            return Result.Failure(ExistingProjectScopeNeedsDeliverablesError);

        var (added, removed) = outcome.SetDeliverables(deliverableIds);
        if (added.Length == 0 && removed.Length == 0)
            return Result.Success();

        var mapped = outcome.DeliverableIds();
        RaiseWhenKeyed(() => new IntakeRequestOutcomeDeliverablesChangedEvent(Id, Key, outcome.TargetId, added, removed,
            mapped, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records an outcome once the caller has decided the request may take one, checking only what the outcome
    /// itself needs.
    /// </summary>
    private Result RecordOutcome(IntakeRequestOutcomeKind kind, Guid targetId, string? note, IReadOnlyCollection<Guid> deliverableIds,
        Guid addedById, EventActor actor, Instant timestamp)
    {
        Guard.Against.EnumOutOfRange(kind, nameof(kind));
        Guard.Against.Default(targetId, nameof(targetId));
        Guard.Against.Default(addedById, nameof(addedById));
        Guard.Against.Null(deliverableIds);

        if (kind == IntakeRequestOutcomeKind.ExistingProjectScope && string.IsNullOrWhiteSpace(note) && deliverableIds.Count == 0)
            return Result.Failure(ExistingProjectScopeNeedsNoteOrDeliverablesError);

        if (kind != IntakeRequestOutcomeKind.ExistingProjectScope && deliverableIds.Count > 0)
            return Result.Failure(DeliverablesNeedExistingProjectScopeError);

        if (_outcomes.Any(o => o.TargetId == targetId))
            return Result.Failure(DuplicateOutcomeError);

        var outcome = new IntakeRequestOutcome(Id, kind, targetId, note, deliverableIds, addedById, timestamp);
        _outcomes.Add(outcome);

        var targetIds = OutcomeTargetIds();
        var mapped = outcome.DeliverableIds();
        RaiseWhenKeyed(() => new IntakeRequestOutcomeAddedEvent(Id, Key, outcome.Kind, outcome.TargetId, outcome.Note,
            targetIds, mapped, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Takes an outcome off the request: it no longer counts the target as what it became. Needs
    /// <see cref="Outcomes"/> loaded.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, which the caller checks, and allowed only while the request is
    /// accepted, as adding is. The target itself is untouched.
    /// </remarks>
    public Result RemoveOutcome(Guid targetId, EventActor actor, Instant timestamp)
    {
        if (StatusCategory != StatusCategory.Active)
            return Result.Failure(OutcomeNeedsAcceptedRequestError);

        var outcome = _outcomes.FirstOrDefault(o => o.TargetId == targetId);
        if (outcome is null)
            return Result.Failure(OutcomeNotFoundError);

        _outcomes.Remove(outcome);

        var targetIds = OutcomeTargetIds();
        var mapped = outcome.DeliverableIds();
        RaiseWhenKeyed(() => new IntakeRequestOutcomeRemovedEvent(Id, Key, outcome.Kind, outcome.TargetId, outcome.Note,
            targetIds, mapped, actor, timestamp));

        return Result.Success();
    }

    /// <summary>The failure for changing an outcome the request does not have.</summary>
    public const string OutcomeNotFoundError = "The request has no outcome pointing at that record.";

    /// <summary>The failure for mapping deliverables to an outcome other than existing project scope.</summary>
    public const string DeliverablesNeedExistingProjectScopeError =
        "Only an existing project scope outcome can name deliverables.";

    /// <summary>
    /// The failure for adding or removing an outcome while the request is not accepted.
    /// </summary>
    public const string OutcomeNeedsAcceptedRequestError =
        "Outcomes can be changed only while the request is accepted.";

    /// <summary>
    /// The failure for recording existing project scope that names neither deliverables nor a note, and so does
    /// not say what the project absorbed.
    /// </summary>
    public const string ExistingProjectScopeNeedsNoteOrDeliverablesError =
        "Name the deliverables that meet this request, or say what the project absorbed from it.";

    /// <summary>
    /// The failure for taking every deliverable off an existing project scope outcome that has no note, which would
    /// leave it saying nothing about what the project absorbed.
    /// </summary>
    public const string ExistingProjectScopeNeedsDeliverablesError =
        "This outcome has no note, so it needs at least one deliverable. To clear them, remove the outcome and add it again with a note.";

    /// <summary>
    /// The failure for recording a second outcome pointing at the same project or work item.
    /// </summary>
    public const string DuplicateOutcomeError =
        "The request already has an outcome pointing at that record.";

    /// <summary>
    /// Files the request under a tag. Needs <see cref="Tags"/> loaded, and <paramref name="desk"/>'s
    /// <see cref="IntakeDesk.TagCategories"/>.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, which the caller checks: tagging is the reviewers' call, and the
    /// request's own people see tags without changing them. In a category that takes one tag, this replaces the
    /// tag the request held there. Allowed whatever the request's status, because filing a closed request is
    /// still filing. The category must be one the request's desk offers, and a free tag needs a desk that allows
    /// them; a tag already carried that the desk would no longer allow stays, and can be removed.
    /// </remarks>
    /// <param name="desk">The request's desk.</param>
    /// <param name="category">
    /// The tag's category, loaded by the caller, or null for a free tag; its
    /// <see cref="IntakeRequestTagCategory.AllowsMany"/> decides whether this replaces or adds.
    /// </param>
    public Result Tag(IntakeRequestTag tag, IntakeRequestTagCategory? category, IntakeDesk desk, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tag);
        Guard.Against.Null(desk);
        if (desk.Id != DeskId)
            throw new ArgumentException("The desk must be the request's own.", nameof(desk));

        if (!tag.IsActive || category is { IsActive: false })
            return Result.Failure(InactiveTagError);

        if (category is null ? !desk.AllowsFreeTags : !desk.Offers(category))
            return Result.Failure(category is null ? FreeTagsNotAllowedError : TagCategoryNotOfferedError);

        if (TagSet.Apply(_tags, tag, category, (tagId, categoryId) => new IntakeRequestTagAssignment(Id, tagId, categoryId)) is { } change)
            RaiseWhenKeyed(() => new IntakeRequestTagsChangedEvent(Id, Key, change.Added, change.Removed, change.TagIds, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// The failure for applying a tag, or a tag in a category, that has been deactivated.
    /// </summary>
    public const string InactiveTagError = TagErrors.InactiveTag;

    /// <summary>
    /// The failure for applying a tag in a category the request's desk does not offer.
    /// </summary>
    public const string TagCategoryNotOfferedError = "This desk does not use that tag category.";

    /// <summary>
    /// The failure for applying a free tag on a desk that does not allow them.
    /// </summary>
    public const string FreeTagsNotAllowedError = "This desk does not allow free tags.";

    /// <summary>
    /// Takes a tag off the request, inactive ones included. Succeeds whether or not the request carried it.
    /// Needs <see cref="Tags"/> loaded.
    /// </summary>
    /// <remarks>
    /// Needs an agent on the request's desk, which the caller checks.
    /// </remarks>
    public Result Untag(Guid tagId, EventActor actor, Instant timestamp)
    {
        if (TagSet.Remove(_tags, tagId) is { } change)
            RaiseWhenKeyed(() => new IntakeRequestTagsChangedEvent(Id, Key, change.Added, change.Removed, change.TagIds, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Swaps a tag the request carries for another in one change, as merging a free tag does. Succeeds, changing
    /// nothing, when the request did not carry <paramref name="fromTagId"/>. Needs <see cref="Tags"/> loaded.
    /// </summary>
    /// <remarks>
    /// An admin's correction across every desk, so the request's desk is not consulted: a merge files requests
    /// under the tag they already meant, whatever their desk offers.
    /// </remarks>
    /// <param name="category">The new tag's category, or null for a free tag, as for <see cref="Tag"/>.</param>
    public Result ReplaceTag(Guid fromTagId, IntakeRequestTag tag, IntakeRequestTagCategory? category, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tag);

        if (!tag.IsActive || category is { IsActive: false })
            return Result.Failure(InactiveTagError);

        if (TagSet.Replace(_tags, fromTagId, tag, category, (tagId, categoryId) => new IntakeRequestTagAssignment(Id, tagId, categoryId)) is { } change)
            RaiseWhenKeyed(() => new IntakeRequestTagsChangedEvent(Id, Key, change.Added, change.Removed, change.TagIds, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Scores the request with its desk's scoring model, adding a snapshot to <see cref="Scores"/> and making it
    /// the <see cref="CurrentScore"/>. Needs <see cref="Scores"/> loaded.
    /// </summary>
    /// <remarks>
    /// An agent's call, like a status change: the requester and participants read the score but never set it.
    /// Allowed while the request is open and frozen once it is Done or Removed, the same rule as the edit lock,
    /// so it follows each company's workflow. A desk with no model is a normal state in which nothing is
    /// scored. Re-scoring never overwrites: every earlier score stays readable.
    /// </remarks>
    /// <param name="desk">The request's desk, whose <see cref="IntakeDesk.ScoringModelFamilyId"/> decides the model.</param>
    /// <param name="model">
    /// The current version of the desk's scoring model, with its family, criteria, scales and outputs loaded.
    /// </param>
    /// <param name="ratingValuesByCriterionId">The value for each criterion, keyed by criterion id.</param>
    /// <param name="selectedLevels">For scale-rated criteria, the chosen level's id and label.</param>
    public Result<IntakeRequestScore> RecordScore(
        IntakeDesk desk,
        ScoringModel model,
        IReadOnlyDictionary<Guid, decimal> ratingValuesByCriterionId,
        IReadOnlyDictionary<Guid, (Guid LevelId, string Label)>? selectedLevels,
        IntakeRequestEditor scorer,
        Instant timestamp)
    {
        Guard.Against.Null(desk);
        Guard.Against.Null(model);
        Guard.Against.Null(ratingValuesByCriterionId);
        Guard.Against.Null(scorer);
        if (desk.Id != DeskId)
            throw new ArgumentException("The desk must be the request's own.", nameof(desk));

        if (desk.ScoringModelFamilyId is null)
            return Result.Failure<IntakeRequestScore>(DeskDoesNotScoreError);

        if (!desk.ScoresWith(model))
            throw new ArgumentException("The model must be the current version of the one the request's desk scores with.", nameof(model));

        if (!scorer.IsDeskAgent || scorer.EmployeeId is not { } scoredById)
            return Result.Failure<IntakeRequestScore>(NotAScorerError);

        if (!IsOpen)
            return Result.Failure<IntakeRequestScore>(ClosedScoreError);

        var calculation = model.CalculateScore(ratingValuesByCriterionId);
        if (calculation.IsFailure)
            return Result.Failure<IntakeRequestScore>(calculation.Error);

        var sequence = _scores.Count == 0 ? 1 : _scores.Max(s => s.Sequence) + 1;
        var score = IntakeRequestScore.CreateSnapshot(Id, model, calculation.Value, ratingValuesByCriterionId,
            selectedLevels, scoredById, timestamp, sequence);

        _scores.Add(score);
        CurrentScore = new IntakeRequestScoreSummary(score.PrimaryValue, timestamp, scoredById, model.Id, score.ScoringModelName);

        var scoreId = score.Id;
        var primaryValue = score.PrimaryValue;
        var modelId = model.Id;
        var modelName = score.ScoringModelName;
        var modelVersion = score.ScoringModelVersion;
        RaiseWhenKeyed(() => new IntakeRequestScoreRecordedEvent(scoreId, Id, Key, modelId, modelName, modelVersion, primaryValue,
            sequence, scoredById, scorer.Actor, timestamp));

        return Result.Success(score);
    }

    /// <summary>
    /// The failure for scoring a request on a desk that has no scoring model.
    /// </summary>
    public const string DeskDoesNotScoreError = "This request's desk does not score its requests.";

    /// <summary>
    /// The failure for a scorer who is not an agent on the request's desk.
    /// </summary>
    public const string NotAScorerError = "Only an agent on the request's desk may score it.";

    /// <summary>
    /// The failure for scoring a request that is Done or Removed.
    /// </summary>
    public const string ClosedScoreError = "A closed request cannot be scored until it is moved back to an open status.";

    /// <summary>
    /// Sets, changes or clears the request's estimate with null.
    /// </summary>
    /// <remarks>
    /// The desk team's call alone — an agent or Desk Admin on the request's desk, the Demand Management Admin, or
    /// the platform for an import — which <see cref="IntakeRequestEditor.IsDeskAgent"/> says. Never the requester,
    /// even while the request is Proposed and they may edit it otherwise. Allowed while the request is open and
    /// frozen once it is Done or Removed. A new estimate must be an estimate value, not a card, on the version the
    /// desk pins; clearing needs no scale, so a request keeps the way out of an estimate its desk no longer uses.
    /// </remarks>
    /// <param name="value">The estimate value, or null to clear the estimate. Blank is not a value.</param>
    /// <param name="desk">The request's desk, whose <see cref="IntakeDesk.EstimationScaleVersionId"/> decides the version.</param>
    /// <param name="scale">
    /// The scale the desk's pinned version belongs to, with its versions loaded, or null when the desk pins none.
    /// </param>
    public Result ChangeEstimate(string? value, IntakeDesk desk, DemandEstimationScale? scale,
        IntakeRequestEstimateSource source, IntakeRequestEditor editor, Instant timestamp)
    {
        Guard.Against.Null(desk);
        Guard.Against.Null(editor);
        Guard.Against.EnumOutOfRange(source, nameof(source));
        if (desk.Id != DeskId)
            throw new ArgumentException("The desk must be the request's own.", nameof(desk));
        var version = scale?.Versions.FirstOrDefault(v => v.Id == desk.EstimationScaleVersionId);
        if ((scale is null) != (desk.EstimationScaleVersionId is null) || version?.Id != desk.EstimationScaleVersionId)
            throw new ArgumentException("The scale must be the one the request's desk pins a version of.", nameof(scale));

        if (!editor.IsDeskAgent)
            return Result.Failure(NotAnEstimatorError);

        if (!IsOpen)
            return Result.Failure(ClosedEstimateError);

        IntakeRequestEstimate? to = null;
        if (value is not null)
        {
            if (version is null)
                return Result.Failure(DeskDoesNotEstimateError);

            if (version.FindEstimate(value) is not { } estimate)
                return Result.Failure(NotAnEstimateValueError);

            to = new IntakeRequestEstimate(estimate.Value.Value, version.Id, estimate.Position, scale!.Name, version.Number);
        }

        // Compared on what the estimate is, not on the frozen name, which a rename since would make differ. A card
        // held in the estimate's place is a difference: clearing takes it off.
        if (to?.Value == Estimate?.Value && to?.ScaleVersionId == Estimate?.ScaleVersionId && EstimateCard is null)
            return Result.Success();

        SetEstimate(to, source, editor.Actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Writes the consensus of a planning poker round about the request: an estimate value sets the estimate, and
    /// a card such as <c>?</c> clears it and is held in its place (<see cref="EstimateCard"/>).
    /// </summary>
    /// <remarks>
    /// Decided again at the moment of publishing, whatever held when the round was added: the publisher must be on
    /// the desk team, the request open, and its desk must still pin the version the session voted on. A refusal
    /// changes nothing. Whatever the request held before is overwritten, a manual estimate included. Publishing
    /// what the request already holds changes nothing and raises nothing.
    /// </remarks>
    /// <param name="value">The round's consensus: an estimate value or a card of the session's version.</param>
    /// <param name="desk">The request's desk.</param>
    /// <param name="scale">
    /// The scale the desk's pinned version belongs to, with its versions loaded, or null when the desk pins none.
    /// </param>
    /// <param name="sessionScaleVersionId">The scale version the round's session voted on.</param>
    /// <param name="round">The round being published.</param>
    public Result PublishPokerRound(string value, IntakeDesk desk, DemandEstimationScale? scale, Guid sessionScaleVersionId,
        IntakeRequestEstimatePokerRound round, IntakeRequestEditor editor, Instant timestamp)
    {
        Guard.Against.Null(desk);
        Guard.Against.Null(round);
        Guard.Against.Null(editor);
        if (desk.Id != DeskId)
            throw new ArgumentException("The desk must be the request's own.", nameof(desk));
        var version = scale?.Versions.FirstOrDefault(v => v.Id == desk.EstimationScaleVersionId);
        if ((scale is null) != (desk.EstimationScaleVersionId is null) || version?.Id != desk.EstimationScaleVersionId)
            throw new ArgumentException("The scale must be the one the request's desk pins a version of.", nameof(scale));

        if (!editor.IsDeskAgent)
            return Result.Failure(NotAnEstimatorError);

        if (!IsOpen)
            return Result.Failure(ClosedEstimateError);

        if (version is null || version.Id != sessionScaleVersionId)
            return Result.Failure(DeskLeftSessionScaleError);

        IntakeRequestEstimate? to = null;
        string? toCard = null;
        if (version.FindEstimate(value) is { } estimate)
            to = new IntakeRequestEstimate(estimate.Value.Value, version.Id, estimate.Position, scale!.Name, version.Number);
        else if (version.FindCard(value) is { } card)
            toCard = card.Value;
        else
            return Result.Failure(NotAScaleValueError);

        if (to?.Value == Estimate?.Value && to?.ScaleVersionId == Estimate?.ScaleVersionId && toCard == EstimateCard)
            return Result.Success();

        SetEstimate(to, IntakeRequestEstimateSource.PokerRound, editor.Actor, timestamp, toCard, round);

        return Result.Success();
    }

    /// <summary>
    /// Clears the estimate of an open request, or the card held in its place, because its desk changed estimation
    /// scale and chose to clear them.
    /// </summary>
    /// <remarks>
    /// Only <see cref="IntakeDesk.ChangeEstimationScale"/> calls it, so the desk's decision and the clears it causes
    /// are one change.
    /// </remarks>
    internal void ClearEstimateForScaleChange(EventActor actor, Instant timestamp)
    {
        if (!IsOpen || (Estimate is null && EstimateCard is null))
            return;

        SetEstimate(null, IntakeRequestEstimateSource.ScaleChange, actor, timestamp);
    }

    /// <summary>
    /// Replaces the estimate and the card held in its place together, so a change to either clears the other.
    /// </summary>
    private void SetEstimate(IntakeRequestEstimate? to, IntakeRequestEstimateSource source, EventActor actor, Instant timestamp,
        string? toCard = null, IntakeRequestEstimatePokerRound? pokerRound = null)
    {
        var from = Estimate?.ToDetails();
        var fromCard = EstimateCard;
        Estimate = to;
        EstimateCard = to is null ? toCard : null;
        var toDetails = to?.ToDetails();
        var heldCard = EstimateCard;

        RaiseWhenKeyed(() => new IntakeRequestEstimateChangedEvent(Id, Key, from, toDetails, source, actor, timestamp,
            fromCard, heldCard, pokerRound));
    }

    /// <summary>
    /// The failure for publishing a poker round after the request's desk moved off the scale version its session
    /// voted on.
    /// </summary>
    public const string DeskLeftSessionScaleError =
        "The request's desk no longer estimates on the scale version this session voted on.";

    /// <summary>
    /// The failure for publishing a consensus that is neither an estimate value nor a card of the desk's scale version.
    /// </summary>
    public const string NotAScaleValueError = "The consensus is not a value on the desk's estimation scale.";

    /// <summary>
    /// The failure for estimating a request on a desk that has no estimation scale.
    /// </summary>
    public const string DeskDoesNotEstimateError = "This request's desk does not estimate its requests.";

    /// <summary>
    /// The failure for an estimate value that is not an estimate value of the desk's scale version.
    /// </summary>
    public const string NotAnEstimateValueError = "Choose an estimate value from the desk's estimation scale.";

    /// <summary>
    /// The failure for an estimator who is not on the request's desk team.
    /// </summary>
    public const string NotAnEstimatorError = "Only an agent on the request's desk may estimate it.";

    /// <summary>
    /// The failure for estimating a request that is Done or Removed.
    /// </summary>
    public const string ClosedEstimateError = "A closed request cannot be estimated until it is moved back to an open status.";

    /// <summary>
    /// Records that the request is being deleted, or refuses when it has moved through review. Removing it
    /// is the caller's.
    /// </summary>
    /// <remarks>
    /// Refused once the request has status history beyond its initial status, because by then it is part of
    /// the record of a decision; withdrawing is the requester's way out and declining the desk's. A request
    /// with outcomes is always refused by that rule, since outcomes are added only once it is accepted. A
    /// request others are marked duplicates of is
    /// refused as well, because their pages point at it. Both refusals read the same, because the duplicates
    /// may be on desks the deleter cannot see, and saying they exist would disclose them.
    /// </remarks>
    /// <param name="hasDuplicates">Whether any request is marked a duplicate of this one, visible to the deleter or not.</param>
    public Result Delete(bool hasDuplicates, EventActor actor, Instant timestamp)
    {
        if (HasLeftItsInitialStatus || hasDuplicates)
            return Result.Failure(PartOfARecordError);

        AddDomainEvent(new IntakeRequestDeletedEvent(Id, Key, Title, DeskId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// The failure for deleting a request that has moved through review or that other requests point at.
    /// </summary>
    public const string PartOfARecordError =
        "This request is part of the record of a review, so it cannot be deleted. Decline it instead.";

    /// <summary>
    /// Submits a request to a desk through Wayd's own form. Refused when the desk is closed to new requests, or
    /// the channel is not one the desk offers. Needs <paramref name="desk"/>'s <see cref="IntakeDesk.Channels"/>
    /// loaded.
    /// </summary>
    /// <remarks>
    /// A desk offering channels requires one; a desk offering none takes the request without one. Which desks a
    /// requester may pick is the submit form's rule, not the request's.
    /// </remarks>
    /// <param name="companyChannels">The company's channels, from which the desk's offered ones are read.</param>
    /// <param name="initialStatus">
    /// The status meaning Submitted in the workflow governing <paramref name="desk"/>, resolved by the caller,
    /// since the domain never loads a workflow.
    /// </param>
    public static Result<IntakeRequest> Submit(
        string title,
        string description,
        string? expectedBenefits,
        Guid requesterId,
        Guid submittedById,
        IntakeDesk desk,
        IEnumerable<IntakeChannel> companyChannels,
        IntakeChannel? channel,
        IntakeRequestNeedBy? needBy,
        StatusRef initialStatus,
        EventActor actor,
        Instant timestamp)
    {
        Guard.Against.Null(desk);

        if (channel is null)
        {
            if (desk.OfferedFrom(companyChannels).Any())
                return Result.Failure<IntakeRequest>(ChannelRequiredError);
        }
        else if (!desk.Offers(channel))
        {
            return Result.Failure<IntakeRequest>(ChannelNotOfferedError);
        }

        return Create(title, description, expectedBenefits, requesterId, submittedById, desk, channel, needBy,
            origin: null, initialStatus, actor, timestamp);
    }

    /// <summary>
    /// Creates a request on a desk from outside Wayd's submit form: an upstream system or an import. Refused when
    /// the desk is closed to new requests or the channel is archived.
    /// </summary>
    /// <remarks>
    /// The channel records where the ask came from, so it may be any active company channel whether or not the
    /// desk offers it, or none. An agent routing and an upstream system naming a desk are allowed desks a
    /// requester cannot pick. <see cref="Submit"/> is the form's way in, holding the request to the desk's
    /// channels.
    /// </remarks>
    /// <param name="initialStatus">
    /// The status meaning Submitted in the workflow governing <paramref name="desk"/>, resolved by the caller,
    /// since the domain never loads a workflow.
    /// </param>
    public static Result<IntakeRequest> Create(
        string title,
        string description,
        string? expectedBenefits,
        Guid requesterId,
        Guid submittedById,
        IntakeDesk desk,
        IntakeChannel? channel,
        IntakeRequestNeedBy? needBy,
        IntakeRequestOrigin? origin,
        StatusRef initialStatus,
        EventActor actor,
        Instant timestamp)
    {
        Guard.Against.Null(desk);
        Guard.Against.Null(initialStatus);
        if (initialStatus.Alias != (int)IntakeRequestStatusAlias.Submitted)
            throw new ArgumentException("A request starts in the status meaning Submitted.", nameof(initialStatus));

        if (!desk.IsOpen)
            return Result.Failure<IntakeRequest>("This desk is not accepting new requests.");

        if (channel is { IsActive: false })
            return Result.Failure<IntakeRequest>("An archived channel cannot be given to a request.");

        var request = new IntakeRequest(title, description, expectedBenefits, requesterId, submittedById, desk.Id,
            channel?.Id, needBy, origin);
        request.ApplyStatus(initialStatus, actor, timestamp);

        // Deferred because Key is database-generated: an event raised here would carry Key 0. Every other
        // value is captured now, so the event records the request as submitted even if it changes before the
        // first save.
        var createdTitle = request.Title;
        var createdDeskId = request.DeskId;
        var createdChannelId = request.ChannelId;
        var createdRequesterId = request.RequesterId;
        var createdNeedBy = request.NeedBy?.ToDetails();
        var createdStatusId = request.StatusId;
        var createdStatusCategory = request.StatusCategory;
        var createdStatusAlias = request.StatusAlias;

        request.AddPostPersistenceAction(() => request.AddDomainEvent(new IntakeRequestCreatedEventV2(
            request.Id,
            request.Key,
            createdTitle,
            createdDeskId,
            createdChannelId,
            createdRequesterId,
            createdNeedBy,
            createdStatusId,
            createdStatusCategory,
            createdStatusAlias,
            actor,
            timestamp)));

        return request;
    }

    private Result? EditRefusal(IntakeRequestEditor editor) =>
        CanEdit(editor)
            ? null
            : Result.Failure(StatusCategory switch
            {
                StatusCategory.Done or StatusCategory.Removed => "A closed request cannot be edited until it is moved back to an open status.",
                StatusCategory.Active => "Once a request is accepted, only agents on its desk may edit it.",
                _ => "Only the requester or an agent on the request's desk may edit this request.",
            });

    /// <summary>
    /// Throws for a status of another workflow: moving a request onto a different workflow is a switch, which
    /// only <see cref="Reroute"/> and a reassignment make.
    /// </summary>
    private void RequireOwnWorkflow(StatusRef status)
    {
        if (status.WorkflowId != StatusWorkflowId)
            throw new ArgumentException("The status belongs to a workflow other than the one governing the request.", nameof(status));
    }

    private Guid[] ParticipantIds() => [.. _participants.Select(p => p.EmployeeId)];

    private Guid[] OutcomeTargetIds() => [.. _outcomes.Select(o => o.TargetId)];

    /// <summary>
    /// Raises the event now, or once the save assigns <see cref="Key"/> when the request is not yet persisted,
    /// so no event carries Key 0.
    /// </summary>
    private void RaiseWhenKeyed(Func<DomainEvent> createEvent)
    {
        if (Key == 0)
        {
            AddPostPersistenceAction(() => AddDomainEvent(createEvent()));
        }
        else
        {
            AddDomainEvent(createEvent());
        }
    }
}
