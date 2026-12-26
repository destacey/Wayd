---
name: wayd-intake
description: Read before calling the Wayd MCP tools named IntakeRequests_*, IntakeDesks_*, IntakeChannels_*, IntakeRequestTagCategories_*, IntakeRequestTags_* or IntakeEmployeeOptions_*. Guides agents working with Wayd intake requests via the Wayd MCP server — raising a request for the user or on someone's behalf, finding out where a request stands and why, reviewing requests on a desk (status changes, assignment, tags, estimates, participants, moving a request to another desk, recording the projects a request became), asking the requester a question while moving the request, and setting up desks, channels and tag categories. Use when the user asks to raise, submit or log a request for delivery capacity, asks what happened to a request or which of their requests are open, names a request by its number, triages, scores, estimates, ranks or decides requests on a desk they work, or administers Demand Management.
---

# Wayd Intake Requests

The intake tools are in the `intake` toolset. They and this skill are offered only while the organization has Demand Management turned on (Settings → System → Modules). If a call that worked before is refused as an unknown tool or answers 404 for a request you just read, the module may have been turned off: say so rather than retrying.

An **intake request** is one ask for delivery capacity that is not yet a project or a work item. It is reviewed on one **desk** — a review responsibility, not a team — whose **members** are **Agents**, who act on its requests, and **Desk Admins**, who also run the desk. Being named on a desk is all it takes; working one desk gives nothing on another. The **Demand Management Admin** acts as a Desk Admin on every desk, but only in Wayd's web app with admin access turned on, never through these tools: here an administrator can do only what their own desk roles allow. Every request moves through its desk's review **workflow** of statuses.

## Reference

Read the matching file before working in these areas. The rules on this page still apply there.

| File | Read it when |
| --- | --- |
| [reference/administration.md](reference/administration.md) | Creating, changing or deleting a desk or its members and workflow, or managing channels, tag categories and tags |

## Before any change

Confirm every change with the user before you make it. Before a call that creates, updates, tags, sets, moves, changes the status of, or deletes anything, tell the user what will happen — the record, what it will look like afterwards, and anything replaced or removed with it — and wait for their go-ahead. A request names the goal, not the details you worked out to reach it, and Wayd records are shared by everyone who plans from them, so the user approves the details. Reads need no confirmation.

When the user approves, do exactly what they approved. An option you offered that they did not take up stays undone unless they ask for it.

## Identifiers and people

A request has a UUID `id` and a sequential number, its `key`. Tools whose parameter is `idOrKey` take either; every other tool takes the UUID, so look the request up first. Desks likewise have an `id` and a `key`.

Requester, participant, assignee, member and `committedById` fields take **employee ids**. `IntakeEmployeeOptions_GetList` lists the active employees a request can name, by name, and needs no permission to view employees: filter it once for everyone you need. If several match a name, ask which one. For the caller themselves, use `Me_GetProfile` (see the `wayd-users` skill).

## Submitting a request

`IntakeRequests_Submit` needs the caller's account to be linked to an employee: that employee is recorded as the submitter, and as the requester unless `requesterId` names someone else. If the call is refused because the account is not linked, tell the user to ask an administrator to link it; there is no way around it.

1. **Choose the desk.** Call `IntakeDesks_GetList` with `submittableOnly: true` — only open desks a requester can pick. Match the ask against each desk's `description`, which says what kind of ask it takes; never choose by the desk's name or its members. If one desk fits, say which. If several could, ask the user, quoting the descriptions. If none is returned, nothing can be submitted now. The choice only decides who looks first: the desk can move the request.
2. **Choose the channel.** Call `IntakeChannels_GetList` with the desk's `deskId`. If it returns channels, `channelId` is required: ask the user where the request came from (a customer, support, a stakeholder…) and match it to a channel's name and description. Do not guess one. If it returns none, leave `channelId` out.
3. **Write the ask.** `title` is one line, at most 256 characters, and on most desks **everyone who can view requests reads it**, even where the detail stays with the desk: tell the user, and keep confidential names, customers and figures out of it. `description` is the ask in full and is required. `expectedBenefits` — what gets better, and for whom — is optional but is what reviewers weigh when capacity is short, so ask for it.
4. **The requester.** Leave `requesterId` out when the user is asking for themselves. When they submit for someone else, pass that person's employee id; both of them can then follow the request, and only the requester can withdraw it.
5. **A need-by date, only if there is one.** Never invent a date or a basis. A `needBy` carries all of:
   - `date` (`yyyy-MM-dd`)
   - `basis` — `Regulatory`, `Contractual` or `ExternalEvent` when something outside the company sets the date; `Commitment` or `RequesterPreference` when someone here chose it. `IntakeRequests_GetNeedByBases` lists them with their families, and `IntakeRequests_GetNeedByBasisFamilies` names the families
   - `reference` — what the date rests on: the regulation and clause, the contract and clause, the event, or a note
   - for `Commitment` only, and then required: `committedById` (the employee who made the commitment) and `committedOn` (when). Any other basis refuses them
6. **Confirm, then submit.** Show the user the desk, channel, title, description, benefits, requester and need-by as they will be sent, and submit once they agree. Report the request's number (`key`) from the result. It starts in the status of the desk's workflow that means Submitted, whatever the desk calls it.

Before raising a request, it can be worth checking whether the ask already exists: `IntakeRequests_GetList` with `openOnly: true` lists the open requests the caller can see. It has no search, so scan the titles in the result.

## Finding requests

`IntakeRequests_GetList` with `mine: true` lists the requests the caller asked for or submitted, including those entered on someone else's behalf; add `openOnly: true` for those still under review or accepted, and `deskId` for one desk. Without `mine`, it lists every request the caller can see: their own and those on desks they work, plus, with the permission to view requests, those other desks let everyone see. Each item is a summary: number, title, status, desk, requester, channel, assignee, need-by and tags, with `submittedOn` and `statusChangedOn` for how long it has waited.

More filters narrow it, each combining with the rest: `assignedToMe: true` for requests assigned to the caller, `participating: true` for those they were added to as a participant, and `closedSince` (an instant) to keep closed requests only when they closed at or after it, open ones unaffected. `mine: true` with `closedSince` 30 days ago is what the caller asked for that is open or recently finished.

For a desk's queue, pass its `deskId` and `openOnly: true`, then filter the result: no `assignee` is what still needs triage; `needBy` with a fixed basis is what cannot move. `IntakeDesks_GetList` gives each desk the caller works a `waiting` count, with `unassignedCount`, and `unscoredCount` and `unestimatedCount` on a desk that scores or estimates (null on one that does not).

To say what requests became without reading each one, `IntakeRequests_GetOutcomes` takes the same filters as the list and returns each request's outcomes (absent when it has none), as `IntakeRequests_GetIntakeRequest` gives them, with `deliverablesMet` and `deliveryState`.

To say how a request's delivery is going, read `deliveryState` on `IntakeRequests_GetIntakeRequest` or `IntakeRequests_GetOutcomes`: `NotStarted`, `InProgress`, `Blocked`, `Done` or `Cancelled`, rolled up from each outcome's `deliverySignal` — any blocked, else any in progress, else any not started, else any done, else cancelled — and null when no outcome reports one (none recorded, or every target deleted). A new project's signal follows its status, a work item's its status category, and existing project scope's the deliverables it maps that are still on the project. Scope with none still on the project follows the project's status and has `isScopeUndefined` true: tell the user its scope is not yet defined, and offer to map its deliverables. Nothing reports `Blocked` yet. The state is derived, never a status: `Done` does not finish the request, which stays the desk's decision.

## Where a request stands

`IntakeRequests_GetIntakeRequest` takes the request's UUID or number. Read the outcome from:

- `summary.status` — its `name` is what the desk calls the stage; its `category` is what it means, whatever the name:

  | Category | Means |
  | --- | --- |
  | `Proposed` | Open: received and still being reviewed, or waiting on the requester |
  | `Active` | Open: accepted for delivery |
  | `Done` | Delivered |
  | `Removed` | Not going ahead: declined, a duplicate, withdrawn, or a desk's own stage such as deferred |

- `substance.statusReason` — why it is in that status: the desk's reason for declining, deferring, finishing or marking it a duplicate, or the requester's note on withdrawing it. Null when the move needed none.
- `duplicateOf` — the request it gave way to, when it is a duplicate and the caller can see that request. Look that one up to say where the ask went.
- `outcomes` — what an accepted request became: each a `NewProject` (started for it) or `ExistingProjectScope` (an existing project that absorbed it, saying what by its mapped `deliverables`, a `note`, or both), naming the `project` by key and name; or a `WorkItem` (a work item that delivers it, with an optional `note`), naming the `workItem` by key, title, workspace and current status. `project` or `workItem` is null when that record has since been deleted. Everyone who sees the request sees its outcomes. To answer "what happened to my ask" past the decision, look the project or work item up (see the `wayd-ppm` and `wayd-work` skills).
- `summary.assignee` — the desk member who owns it, if anyone does. An owner, not an approver.
- The `can*` flags — what the caller may do to it now (`canEdit`, `canChangeStatus`, `canWithdraw`, …). Offer only what they allow.

For the path it took, `IntakeRequests_GetStatusHistory` lists every status change, newest first, with the status names as they were at the time; `IntakeRequests_GetStatusWorkflow` is the workflow those statuses belong to. `IntakeRequests_GetActivities` is the full history of changes, paged.

A request's score, its ratings and its rank are in its substance: `IntakeRequests_GetScoring` answers not found, and `IntakeRequests_GetScores` leaves the request out, for a caller who cannot read it. Its requester and participants can read the score but not set it.

A request's estimate — `substance.estimate`, its `value` and the `scale` version it was given on — is substance too: `IntakeRequests_GetEstimates` leaves out a request whose estimate the caller cannot read. The requester reads it but never sets it.

### What the caller cannot read

A request is read in tiers, and the tools return only the tiers the caller may read:

- **`substance` is null** when the caller may not read the detail: on a summary-only desk, for someone who is not one of the request's people or the desk's. Say the detail is not visible to them; never describe it as empty. The status history and activity then come without reasons or who made each change.
- **A request answers 404** both when it does not exist and when the caller may not see it, such as one on a private desk they are not part of. Never say which.
- **The desk's internal notes and triage reasoning reach only the desk's agents** and the Demand Management Admin, never anyone outside the desk. Never repeat them to the requester or a participant, and do not speculate about why a desk decided something beyond `statusReason`.

A gap in request numbers can be requests the caller cannot see; it says nothing about them.

## The requester's own changes

- **Edit** with `IntakeRequests_Update` while the request is Proposed (an agent on its desk can edit it while it is open). It **overwrites the whole request**: read it first and send back `title`, `description`, `expectedBenefits`, `channelId` and `needBy` as they are, changing only what the user asked. An omitted `needBy` clears the date, its basis and reference. Send the request's current `channelId` unless the user is changing it: a recorded channel can be changed but not cleared while the desk offers channels, so an omitted one is refused.
- **Withdraw** with `IntakeRequests_Withdraw`, with an optional `note` for the desk. Only the requester can, while it is open — not whoever submitted it on their behalf. It stays on record as Withdrawn, and an agent can reopen it.
- **Give someone access** with `IntakeRequests_AddParticipant` (an employee id): participants read the request but cannot change it. The requester and submitter can, unless the desk is private and does not allow it (`canAddParticipants`).
- **Follow it** with `Me_Follow` (`ownerType` `demand.intake-request` and the request's UUID; see the `wayd-users` skill), where the `following` feature flag is on. A request's requester, assignee and participants are told about its changes without following it; following tells anyone else who can see it. See the `wayd-users` skill for reading and muting notifications.

## The conversation

Each request has one conversation: **replies**, read by everyone who can read the request's detail, and **internal notes**, read only by the desk's agents and the Demand Management Admin. It is held through the `Discussions_*` tools, with `channelType` `demand.intake-request` and the request's UUID as `ownerId`: read the `wayd-discussions` skill before calling them. A closed request can still be asked about.

- **Ask the requester a question** with `IntakeRequests_ChangeStatus`, passing a `reply` (`subject`, `body`) and, as `statusId`, the status option whose `alias` is `2` — Waiting on Requester, whatever the desk calls it. The question is posted and the request moves in one save, and the conversation shows the move on the message. Prefer it to posting and changing the status separately, which leaves the request looking unanswered.

## Reviewing requests on a desk

These need the caller to be an Agent or Desk Admin on the request's desk, or the Demand Management Admin, with an account linked to an employee; `isDeskAgent` and the `can*` flags on `IntakeRequests_GetIntakeRequest` say whether they may.

- **Change its status.** Call `IntakeRequests_GetStatusOptions` first: the statuses it can move to, in workflow order, each with `needsReason` and `needsSurvivingRequest`. Pass the option's `id` as `statusId` to `IntakeRequests_ChangeStatus`. A `reason` is required for declining, marking a duplicate, and finishing a request that has no outcome, and **the requester reads it**: draft it for them, plainly, and have the user approve the wording. A duplicate also needs `duplicateOfId`, a request the caller can see that is not itself a duplicate. Withdrawn is never an option; only the requester withdraws. A `reply` posts a message in the request's conversation with the move (see The conversation).
- **Record what it became** with `IntakeRequests_AddOutcome` while the request is accepted (`canChangeOutcomes`): `kind` `NewProject` or `ExistingProjectScope` with the `projectId`; for existing project scope, say what the project absorbed with its `deliverableIds` (see below), a `note`, or both — one is required, and prefer deliverables, which say when the request is met; use a note alone only when the project has not planned the work as deliverables yet, and offer to map them later; or `kind` `WorkItem` with the `workItemId` and an optional `note`. Pass only the id the kind takes. Find the project with the PPM tools, the work item with the work tools; a project created moments ago may answer "not found" for a short while. Recording an outcome never changes the project or work item, and a request points at each one once. `IntakeRequests_RemoveOutcome` takes one off, by the project's or work item's id, also only while accepted. To list the requests behind a project, call `IntakeRequests_GetProjectIntakeRequests` with its id; behind a work item, `IntakeRequests_GetWorkItemIntakeRequests` with its id. Requests the caller may not see are left out without a trace, so never say how many there might be.
- **Map existing project scope to deliverables**: the parts of the project the request waits for. `IntakeRequests_GetProjectDeliverables` with the request's `id` and the `projectId` lists that project's deliverables, by name, with `statusAlias` (`NotStarted`, `InProgress`, `Accepted`, `Descoped`, or `None` for a company's own status). Pass the chosen ids as `deliverableIds` to `IntakeRequests_AddOutcome`, or later to `IntakeRequests_SetOutcomeDeliverables` with the outcome's `targetId` — which **replaces the outcome's whole mapping**, so send every deliverable it should keep, and an empty list clears it — refused when the outcome has no `note`, which must then be removed and added again with one. Pass `expectedDeliverableIds`, the ids of the outcome's `deliverables` as `IntakeRequests_GetIntakeRequest` returned them; a 409 means someone changed them meanwhile, so read the request again, show the user what changed, and redo the change only if they still want it. Only `ExistingProjectScope` takes deliverables, only that project's, and only while the request is accepted. On `IntakeRequests_GetIntakeRequest`, each outcome lists its `deliverables` with their status and `isOnProject` (false for one deleted from the project, which no longer counts), and `isMet`; the request's `deliverablesMet` is true once every mapped deliverable still on its project is Accepted, false while any is not — a descoped one included — and null when none is mapped. Met never moves the request: when it is true and the request is accepted, tell the user it may be ready to fulfil and let them decide. When it is false and the user asks to finish the request, say which deliverables are not yet accepted before moving it. A deliverable's status reaches the request a moment after it changes in PPM.
- **Assign it** with `IntakeRequests_ChangeAssignee`: a member of the desk, or `null` to unassign. The assignee owns the request; they do not approve it.
- **Move it to another desk** with `IntakeRequests_Reroute` while it is open. The destination must be open to new requests but need not be one the caller works or one requesters can pick. Call `IntakeRequests_GetArrivalStatuses` with the destination `deskId` first: `defaultStatusId` is where it lands unless you pass a `statusId` from `statuses`. A move to a less private desk is refused unless `confirmWiderVisibility` is true — only set it after telling the user that more people will be able to read the request. An assignee who is not on the destination desk is unassigned. Moving never changes the channel.
- **Tag it** with `IntakeRequests_Tag` and `IntakeRequests_Untag`, in the categories the desk uses (`IntakeRequestTagCategories_GetList` with `deskId`). In a category that takes one tag, tagging **replaces** the tag the request had there: say so before you do it.
- **Give it a free tag** — an informal label in no category — with `IntakeRequests_TagByName`, on a desk that allows free tags (`allowsFreeTags` on the desk). It applies the tag in a category the desk uses when exactly one has that name, ignoring case, and is refused when two do; otherwise it applies the free tag with the name, creating it if none exists. Check with `IntakeRequestTags_Search` first and tell the user which will happen. A free tag never replaces another tag, and is deleted once the last request carrying it loses it.
- **Score it** with `IntakeRequests_Score`, only while it is open and only if its desk has a scoring model. Call `IntakeRequests_GetScoring` first: `scoringModel` lists the criteria to rate — a `ratingLevelId` from the criterion's scale, or a `value` for a criterion with no scale — and `scores` holds the earlier ones, newest first, whose ratings are the place to start a re-score from. Every criterion must be rated. `IntakeRequests_PreviewScore` takes the same ratings and calculates without recording. A score is never edited: re-scoring adds one and keeps the history. Ratings are the agents' judgement, so propose them and have the user confirm before recording; the need-by date is not read by any criterion, so weigh it when rating urgency.
- **Rank the desk's requests** with `IntakeRequests_GetScores` (the same `deskId`, `mine` and `openOnly` filters as the list): each request's current score, for those whose score the caller may read. Only scores with `isDeskModel: true` rank together, and only when they come from the same `scoringModel`; values from different models are on different scales and never compare. A score from an earlier version of the desk's model has `isDeskModel: false` too, and needs a re-score; its `scoringModelVersion` says which version it was taken with. `deskRank` on `IntakeRequests_GetScoring` is the request's place among its desk's open requests.
- **Estimate several with the people who can size them** in a planning poker session the desk hosts (needs the `planning-poker` feature flag and the poker View permission; read the `wayd-estimation` skill before calling `PokerSessions_*`). `IntakeDesks_StartPokerSession` takes the desk `id`, a `name`, `requestIds` (open requests on that desk, one round each) and optional `invitedEmployeeIds`; the user must be an agent on the desk and the desk must have an estimation scale. It returns the session's `id` and `key`. `IntakeDesks_AddRequestsToPokerSession` adds more of the desk's open requests to one of its sessions. Each round carries the request's number, and its title and description as the round's label and description, to everyone in the session, whatever the desk's visibility — say so before adding a private desk's request. List a desk's sessions with `PokerSessions_GetSessions` (`hostKind` `IntakeDesk`, `hostId` the desk). A request's estimate changes only when a facilitator publishes its round (`PokerSessions_PublishRound`). `substance.estimateCard` is the card, such as `?`, a published round settled on in place of an estimate: the request is unsized, and why.
- **Estimate it** with `IntakeRequests_ChangeEstimate`, only while it is open and only when `canChangeEstimate` is true. `value` must be one of `estimateValues` on `IntakeRequests_GetIntakeRequest` — the desk's scale version, smallest first, exactly as written there; a card such as `?` is never an estimate. `null` clears it. An estimate keeps the scale version it was given on, and moving a request to a desk on any other version — another scale, a newer version of the same one, or none — clears it. An estimate whose `scale.versionId` differs from the request's `estimationScaleVersionId` is from an earlier version: leave it, or clear it; any value sent is given on the desk's version, so never send the same value just to keep it. Changing it notifies nobody. A size is the desk's judgement, so propose one and have the user confirm it.
- **Compare sizes** with `IntakeRequests_GetEstimates` (the same `deskId`, `mine` and `openOnly` filters as the list): each request's estimate, with its `position` on its scale version. Sort by `position`, never by the text, so `XL` follows `S`; and compare positions only between estimates on the same `scale.versionId`, since a later version can add values and shift them.
- **Remove a participant** with `IntakeRequests_RemoveParticipant`. What they already read stays read.
- **Delete it** with `IntakeRequests_Delete` — a Desk Admin or the Demand Management Admin only, only while it has never left its first status and no other request is a duplicate of it (`canDelete`). It is a last resort and cannot be undone: offer to decline it instead, which keeps the decision on record.
