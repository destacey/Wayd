---
name: wayd-incidents
description: Read before calling the Wayd MCP tools named Incidents_* or IncidentSeveritySets_*. Guides agents working with incidents under Product Management via the Wayd MCP server — finding and reading incidents and their figures, opening one, updating its details, moving it through responding, recovered, closed or canceled, keeping its timeline notes and linked work items, linking or creating its Teams chat, and configuring the severity scales incidents are rated on. Use when the user asks what incidents are open, how an incident is going or how long recovery takes, wants an incident opened, updated, progressed, noted or closed, or needs to keep SEV-1–4, switch to Critical / High / Medium / Low, or define another severity scale.
---

# Wayd incidents

Tools prefixed **`Incidents_`** and **`IncidentSeveritySets_`**, in the `incidents` toolset. Requires the Product Management module and the `incident-management` feature flag.

## Before any change

Confirm every change with the user before you make it: say which incident, what it will look like afterwards, and anything replaced or removed, and wait for their go-ahead. Reads need no confirmation.

## Finding incidents

- `Incidents_GetIncidents` is paged (`page`, `pageSize`), highest key first. Narrow it with `status` (the aliases `Open`, `Responding`, `Resolved`, `Closed`, `Canceled`) and `severityLevelId`, or a Gridify `filter` and `sort` as its description sets out. The values a filter column holds, such as which products or commanders appear, come from `Incidents_GetFilterOptions`.
- `Incidents_GetFigures` answers "how are we doing" across every page, for the `status` and `severityLevelId` filters only — it takes no `filter`, so figures for a text filter such as `title=*checkout` cover every incident: the active count, the longest active incident, and the mean time to recover.
- `Incidents_GetIncident` takes the UUID or the numeric key and returns the whole record: symptoms, remediation, root cause, severity, status, reporter, submitter, commander, products, releases, response dates, durations and Teams chat.
- `Incidents_GetActivities` answers "what changed, when and by whom": every recorded change, newest first and paged. The `payload` of an edit or a status move holds the values before and after; a cancellation's also holds its `reason`, when one was given. A timeline note's entry has its id, author and time but not its text; read that with `Incidents_GetTimelineNotes`. Check `hasNextPage` before concluding something never happened.

Incidents are not in `Search_Records`; find one by key or with the list's `filter` (`title=*checkout`).

## Opening and updating

Every incident change — opening, updating, a lifecycle move, a timeline note, work items, the Teams chat — needs the caller's account linked to an employee; without one it is refused.


- **Open** with `Incidents_CreateIncident`. It needs a `title`, a `severityLevelId` from the selected severity set (`IncidentSeveritySets_GetSets`, the set with `isSelected`), and the `reportedByEmployeeId` — the person who reported it, never assumed to be the caller. The caller is recorded as submitting it. `commanderEmployeeId` is optional. Take employee ids from `Employees_GetList` (the caller's own from `Me_GetProfile`), product ids from `Products_GetProducts`, and release ids from the `wayd-delivery` tools.
- **Update** with `Incidents_UpdateIncident`. It overwrites every field: read the incident first and send back each value that should stay, since an omitted response date or commander is cleared, and `productIds` and `releaseIds` replace the whole set — send every product and release that should stay. `noticedAt` is required.
- **Severity is checked against the selected set on every update.** After `IncidentSeveritySets_SelectSet` has switched scales, an older incident's own `severityLevelId` is refused: tell the user, and have them choose the level in the selected set (`IncidentSeveritySets_GetSets`, the set with `isSelected`) before updating anything else on it.
- Status never changes through an update: use the lifecycle tools below.

## Moving through the lifecycle

1. `Incidents_GetWorkflowActions` lists what the incident's workflow allows from its current status: `BeginResponding`, `MarkRecovered`, `Close` or `Cancel`. Never offer one it does not list.
2. `Incidents_ApplyWorkflowAction` applies one. `BeginResponding` and `MarkRecovered` fill in the response start and recovery dates with `occurredAt`, or now, when those are empty — ask the user when it really happened if that was not now. `Cancel` is for an incident that turned out not to be real, and takes an optional `reason`.

`Incidents_GetStatusWorkflow` shows every status the incident's workflow holds, in order.

## Timeline, work items and Teams chat

- **Timeline notes** are the commander's operational log: `Incidents_GetTimelineNotes` reads them and `Incidents_AddTimelineNote` adds one, at `recordedAt` or now. A note cannot be edited or removed afterwards, so show the user the exact text first. `Incidents_GetTimelineLinkEntries` lists the work items and web links added to, changed on or removed from the incident.
- **Work items**: `Incidents_GetWorkItems` reads the linked work items. `Incidents_SetWorkItems` replaces the whole set: pass every work item that should stay linked as well as the new ones, because one left out is unlinked and an empty list unlinks them all. Find work item ids with `Workspaces_SearchWorkItems` (see the `wayd-work` skill).
- **Teams chat**: `Incidents_LinkTeamsChat` stores a pasted https Teams link (an empty link removes it); Wayd does not join or check the chat. `Incidents_CreateTeamsChat` makes a real group chat through the organization's active Teams connector — check `teamsConnectorConfigured` on the incident first — and adds the reporter, submitter and commander where the tenant has them, plus any `extraEmployeeIds` (in that chat only; they are not stored on the incident). A connector that cannot create the chat leaves the incident unchanged. It contacts people outside Wayd, so be explicit about who will be added before calling it.
- **Web links** on an incident use the `Links_*` tools with `ownerType` `product.incident` (see the `wayd-links` skill).
- **Conversation**: an incident's discussion is held through the `Discussions_*` tools, with `channelType` `product.incident` and the incident's UUID as `ownerId`. Read the `wayd-discussions` skill before calling them. Timeline notes are not part of the conversation.

## Severity sets

1. `IncidentSeveritySets_GetSets` — see seeded scales, custom scales, levels (most severe first), and which set is `isSelected`.
2. `IncidentSeveritySets_SelectSet` — switch the organization to a different active scale. Incidents keep the level they have, but any later update to one must re-rate it from the new scale, so say so before switching.
3. To add a scale: `IncidentSeveritySets_CreateSet` with at least two `levelNames`, most severe first.

System sets (`isSystem: true`) cannot be updated or deleted. The selected set cannot be deactivated or deleted. Removing a level from a custom set fails while an incident still uses that level id.
