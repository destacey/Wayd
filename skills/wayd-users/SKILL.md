---
name: wayd-users
description: Read before calling the Wayd MCP tools named Users_*, Me_* or Search_*, and before putting a person into any role or assignee field. Guides agents working with Wayd users via the Wayd MCP server, finding out who the person asking is, and resolving a person's name to the employee id that role and assignee fields require. Use when a request is about the person asking (my tickets, my teams, projects I manage, my allocations), when looking up a user, or when a project, program, or portfolio role list (sponsorIds, ownerIds, managerIds, memberIds), a task's assigneeIds, or an activity-history payload needs a person matched to an id, and when the user names a record without saying which area it is in.
---

# Wayd Users

## Before any change

Confirm every change with the user before you make it. Before a call that creates, updates, tags, sets, moves, changes the status of, or deletes anything, tell the user what will happen — the record, what it will look like afterwards, and anything replaced or removed with it — and wait for their go-ahead. A request names the goal, not the details you worked out to reach it, and Wayd records are shared by everyone who plans from them, so the user approves the details. Reads need no confirmation.

When the user approves, do exactly what they approved. An option you offered that they did not take up — deleting a record you had just retired, say — stays undone unless they ask for it.

## User id versus employee id

A user is a sign-in account; an employee is the person record that holds roles and work. Every role and assignee field in Wayd takes an **employee id**, never a user id:

- Project, program, and portfolio role lists: `sponsorIds`, `ownerIds`, `managerIds`, `memberIds`
- Task `assigneeIds`
- `employeeId` filters on the project tools
- People in most activity-history payloads — identity events (users created, locked out, linked to an employee) carry user ids instead

A user `id` in any of these does not identify the person.

For anything about the employee record beyond resolving a name to its id — reporting lines, team memberships, assigned work, time away, allocations — see the `wayd-employees` skill.

To give someone a role, append their employee id with a patch tool — `Projects_Patch` (or `Programs_Patch`, `Portfolios_Patch`) with `[{ "op": "add", "path": "/managerIds/-", "value": "<employeeId>" }]`, or `Tasks_PatchProjectTask` with `/assigneeIds/-` — which keeps everyone already in the role. To replace the whole record instead, follow wayd-ppm's update checklist.

The exception is a story map's owner: `StoryMaps_ChangeStoryMapOwner` takes the user `id`.

## Questions about yourself

When the request is about the person asking — "show me my tickets", "which teams am I on", "where am I the project manager" — never list users or employees to find them. Those lists need the Users or Employees view permission, which most people do not hold, and nobody needs it to see their own records.

The `Me_*` tools act for the caller and take no id:

| Question | Tool |
| --- | --- |
| Who am I, and which employee am I? | `Me_GetProfile` — `employee.id` is the id employeeId, role and assignee parameters take for you; `userId` is for parameters that say they take a user id |
| What am I involved in? Where should I start? | `Me_GetHomeContext` — counts only: your teams, approved and active projects by role, intake desks by role and open requests you raised, open risks assigned to you, products your teams work on, and active roadmaps you own; then list what a count points to with the tools below |
| Which teams am I on? | `Me_GetTeamMemberships` — membership and the member roles you hold |
| How is my time split across teams? | `Me_GetAllocations` (team-capacity-management flag) |
| What ships next on my teams' products? What has slipped? | `Me_GetUpcomingReleases` — releases and versions not yet released, targeted within `days` (default 14) or past target (`isPastTarget`); a release counts through its product line or what it carries, listed in `teamProducts`. `releases` is null without View Releases, `versions` null without View Delivery. For anything else about a release or version, see the `wayd-delivery` skill |
| What are my tickets? | `Me_GetWorkItems` — pass `statusCategories` `Proposed` and `Active` for open work |
| How many tickets did I finish? | `Me_GetDoneWorkItemCount` — pass `doneFrom`, and `doneTo` for a closed period |
| Where am I the project manager (or sponsor, owner, member)? | `Projects_GetProjects` with `role` and no `employeeId`: a role filter defaults to the caller |
| My projects at a glance, how many of my tasks are late | `Projects_GetMyProjectsSummary`, `Projects_GetMyProjectsTaskMetrics` |
| What are my project tasks? Which are overdue? | `Projects_GetMyTasks` — open tasks and milestones assigned to you on Approved and Active projects, soonest due first |
| Which project deliverables do I own? | `Projects_GetMyDeliverables` — open deliverables you own, past target first |
| Risks assigned to me | `Risks_GetMyRisks` |
| What do I follow? What needs a look? Follow or unfollow this project | `Me_GetFollows` (with `view`), `Me_GetFollowCounts`, `Me_GetFollowedRecord`; `Me_Follow` / `Me_Unfollow` (following feature flag) |
| What changed on the things I care about? Do I have anything unread? | `Me_GetNotifications` (with `unreadOnly`), `Me_GetUnreadNotificationCount`; mark read with `Me_MarkRecordNotificationsRead` or `Me_MarkAllNotificationsRead` (following feature flag) |
| Who mentioned me? Is anyone waiting on a reply from me? | `Me_GetNotifications` and `Me_GetUnreadNotificationCount` with `reason` `Mentioned` and `Thread`; open the message with `Discussions_GetMessage` (following feature flag) |
| Stop telling me about this project. Why don't I hear about X? What have I muted? | `Me_MuteRecord` / `Me_UnmuteRecord`, `Me_MuteReason` / `Me_UnmuteReason`; check with `Me_GetRecordMuteStatus`, list with `Me_GetMutedRecords` and `Me_GetReasonMutes` (following feature flag) |

### Following

`Me_Follow`, `Me_Unfollow` and `Me_GetFollowStatus` take an `ownerType` — `ppm.project`, `ppm.program`, `planning.planning-interval-objective`, `demand.intake-request` or `product.incident` — and the record's UUID as `ownerId`, never its key: look the record up first. Following acts only for the caller; there is no way to make someone else a follower, so do not offer one. It grants nothing: a record the caller cannot read answers 404 rather than being followed, and drops out of `Me_GetFollows` once they lose access. Following twice and unfollowing something not followed both succeed without changing anything. Following a record puts its changes in the follower's notifications; it sends no email or message.

`Me_GetFollows` is paged and lists every kind together, most recently changed first; `ownerType` takes one kind or several to narrow it; `sort` (`LastChanged` or `Followed`) and `direction` (`Descending` or `Ascending`) change the order, so `direction: Ascending` finds the records that have gone quiet longest, and `search` matches a name or an exact key. For "what needs my attention", pass `view`: `Unhealthy`, `ChangedRecently` (the last seven days) or `Closed` (finished, the ones worth unfollowing); `Me_GetFollowCounts` gives every count in one call. To say what changed on one record since the user followed it, use `Me_GetFollowedRecord`, whose `changesSinceFollowed` is that record's activity.

### Notifications

`Me_GetNotifications` lists one entry per record, newest change first: the record, the newest `event` (`StatusChanged`, `HealthReported`, `TimelineChanged`, `RolesChanged`, `Withdrawn`, `AssigneeChanged` and so on), who made it (`actor`, null when the user may not see who changed that record), and `reasons` — `Following` for a record the user follows, `Role` for one they hold a role on or whose team owns it, for intake requests `Requester` (they asked for it), `Assigned` (it is assigned to them), `Participant` (they were given it, or submitted it for someone else) and `Desk` (it waits, unassigned, on a desk they triage), and for a message in a record's conversation `Mentioned` (it mentions them) and `Thread` (a reply in a thread they started or replied in). Pass `reason` once or more to keep only notifications told for one of those reasons — `Mentioned` and `Thread` together are the conversations that asked for the user — and each entry then counts, and leads with, those alone; `Me_GetUnreadNotificationCount` takes the same filter. An entry read with `reason` `Mentioned` or `Thread` leads with a discussion message and carries its id as `eventId` (an incident's timeline note, also `MessagePosted`, is never told as `Mentioned` or `Thread` and carries no message id): read it with `Discussions_GetMessage` (`channelType` is the entry's `record.ownerType`, `ownerId` its `record.id`), and for a reply read its `parentMessageId` the same way to see the thread. `count` and `unreadCount` say how many changes the entry collapses; for the detail of each, read the record's activity. Nobody is told about their own changes or about imports, and a record the user can no longer read is left out, so never infer that a missing entry means nothing happened. The list pages by cursor: for more, pass the response's `nextCursor` as `before`, and stop when it is null. If a result was cut for length, the cursor still points past the entries that were cut, so ask again with a smaller `pageSize` rather than following it. `Me_GetUnreadNotificationCount` counts records, not changes, and stops at 99 (`isCapped`). Mark read only when the user asks: `Me_MarkRecordNotificationsRead` for one record (by `ownerType` and UUID) — prefer it, since an entry is the whole record — `Me_MarkNotificationRead` for just an entry's newest notification (its `latestNotificationId`), `Me_MarkAllNotificationsRead` for everything; reading the list does not mark anything read. Notifications are in-app only: there is no email, Teams or push.

### Muting

A user can mute a record (`Me_MuteRecord`, by `ownerType` and UUID) to hear nothing more about it for any reason, or mute a reason (`Me_MuteReason` with `Following`, `Requester`, `Participant`, `Assigned`, `Mentioned`, `Desk`, `Role` or `Thread`) to stop being told for that reason on every record; any other reason answers 422. Mute only when the user asks, and only for themselves — there is no way to mute for someone else. A muted reason removes only that reason: someone who follows a project and manages it is still told about it after muting `Role`. Muting changes nothing else: the user keeps their access and roles, still follows what they followed, and a record they cannot read answers 404 rather than being muted. Muting a record also marks its notifications read. `Me_MuteRecord` answers `wasAlreadyMuted`; if it is true the user had muted the record before, so never unmute it as an "undo" of this call. A mute applies when a notification would be written, so unmuting brings back nothing that happened while muted — say so before unmuting if the user expects to catch up, and point them to the record's activity instead. When a user asks why they hear nothing about a record, check `Me_GetRecordMuteStatus` and `Me_GetReasonMutes` before anything else; `Me_GetMutedRecords` lists every muted record they can still read, most recently muted first, with `isFollowing`.

For anything else about yourself, take `employee.id` from `Me_GetProfile` and pass it to the tool's `employeeId` (or role) parameter. If `employee` is null, the account is not linked to an employee, so nothing in Wayd is recorded against the caller as a person: say so rather than substituting the user id.

## Resolving a name to an employee id

1. Call `Users_GetUsers` once and filter the result for every person you need. Do not call `Users_GetUser` per person.
2. For each match, take **`employee.id`** — not the user's own `id`. `employee` also carries the person's `name` and integer `key`.
3. If `employee` is null, that user has no employee record and cannot hold a role or be assigned a task. Tell the user rather than substituting the user id.
4. If `isActive` is false, the account is deactivated. Confirm with the user before giving that person a role or a task.
5. If several users match a name, ask which one. Do not pick for them.

To go the other way (employee id in a payload to a name), match it against `employee.id` in the same `Users_GetUsers` result. Some employees have no user account, so an unmatched id is not an error — report it as an id.

If `Users_GetUsers` is denied (it needs the Users view permission), take employee ids from a record the person is already on instead: the role lists on `Projects_GetProject` or the members of `Projects_GetProjectTeam`.

## Finding a record by name

When the user names a record — "the Atlas project", "PI 2026.1", "the checkout epic" — and you do not know which area it is in, `Search_Records` looks for `query` (2 to 256 characters) among work items, workspaces, teams and teams of teams, employees, planning intervals and their iterations, teams and objectives, sprints, roadmaps, portfolios, programs, projects and strategic initiatives. It is offered on every connection, whatever toolsets were chosen.

- **What it matches.** Work items, workspaces, teams, planning interval teams and projects match on name or key (a team on its code). Every other kind matches on name only, so a planning interval's, program's or portfolio's number is never found: search its name. Employees match on first name or last name separately, so "Jane Smith" finds nobody; search "Smith" and pick from the results. Inactive teams and employees are left out.
- **What comes back.** Results are grouped by kind, only for kinds the caller may view and that matched, each with its first `maxResultsPerCategory` matches (5 by default, up to 25) and `totalCount`. When `totalCount` is larger than the matches shown, search for something more specific rather than raising the limit.
- **Following a match.** Each match carries `entityType`, `key` and sometimes `auxKey`:

| `entityType` | Read it with |
| --- | --- |
| `WorkItem` | `Workspaces_GetWorkItem`: `auxKey` is the workspace key (`idOrKey`), `key` the `workItemKey` |
| `Team`, `TeamOfTeams` | `key` is the team's code; `auxKey` is the numeric key `Teams_GetTeam` or `TeamsOfTeams_GetTeamOfTeams` takes |
| `PlanningIntervalIteration`, `PlanningIntervalObjective` | `auxKey` is the planning interval's key, `key` the iteration's or objective's |
| `PiTeam` | `auxKey` is `{planningIntervalKey}\|{teamCode}`, the code in lower case |
| `Iteration` | A sprint: `key` is the `idOrKey` `Sprints_GetSprint` takes |
| Any other | `key` is the `idOrKey` of that area's get tool |

- Several matches of the same kind mean the user must choose: list them and ask. Do not pick for them.
- Incidents, products and releases are not searched; use their own list tools. When you already know the area, that area's own search or list tool is more precise — `Workspaces_SearchWorkItems` for work items, `Users_GetUsers` for a person's employee id.
