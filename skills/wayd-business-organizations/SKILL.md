---
name: wayd-business-organizations
description: Read before calling the Wayd MCP tools named BusinessOrganizations_* or BusinessOrganizationLevelLabels_*. Guides agents working with Wayd business organizations — the divisions, departments and other accountable parts at the top of the company — via the Wayd MCP server, including reading the tree on a past or future day, planning a reorganisation, correcting a parent that was recorded wrongly, ending an organization, and the level labels. Use when someone asks who a part of the business belongs to, what the company looked like or will look like on a date, or to create, move, correct, end or delete a business organization.
---

# Wayd Business Organizations

The `BusinessOrganizations_*` and `BusinessOrganizationLevelLabels_*` tools are in the `organization` toolset. They need the `business-organizations` feature flag; while it is off none is offered, so say the feature is turned off when one you need is missing.

## Before any change

Confirm every change with the user before you make it. Before a call that creates, updates, moves, corrects, cancels, ends, reinstates, reorders or deletes anything, tell the user what will happen — the organization, its parent and dates afterwards, and everything beneath it that moves with it — and wait for their go-ahead. A request names the goal, not the details you worked out to reach it, and Wayd records are shared by everyone who plans from them, so the user approves the details. Reads need no confirmation.

When the user approves, do exactly what they approved. An option you offered that they did not take up stays undone unless they ask for it.

## What a business organization is

A part of the company that is accountable for work, such as a division or a department. There is one tree for the whole company, with one **root** that has no parent and cannot be moved, ended or deleted, though it can be renamed. The tree has at most seven levels on any day, counting the root.

- It is **not a team**. Teams and teams of teams deliver work and have their own tools (`wayd-teams`). When "organization", "department" or "group" could mean either, ask.
- An employee's `department` is free text from the people system and is not connected to it.
- It **restricts nothing**. Never tell a user that placing an organization changes who can see something.

A **level label**, such as Division, only describes an organization. It does not decide how deep the organization sits, and two at one level may have different labels.

## Dates

Each organization is beneath its parent for a dated period, and the periods follow each other with no gap. Days are `YYYY-MM-DD`, first and last day inclusive, and may be past or future. `state` is worked out from them for today: `Planned`, `Active` or `Ended`.

Only the place in the tree is dated. A name, code or label is the current one whatever day you ask about.

`BusinessOrganizations_GetTree` with `asAt` answers "what did it look like in March" and "what will it look like after the reorganisation". Say which day you used.

## Choosing the right change

| What happened | Tool |
| --- | --- |
| It really moved, or will, on a day | `BusinessOrganizations_Move` — the old parent stays in its history |
| The parent or start day was recorded wrongly | `BusinessOrganizations_CorrectParentPeriod` — history is rewritten |
| A move is not happening, or never did | `BusinessOrganizations_CancelMove` |
| It closed, or will | `BusinessOrganizations_End` with its last day |
| Its last day was recorded wrongly | `BusinessOrganizations_CorrectEnd` |
| It should not have been ended | `BusinessOrganizations_Reinstate` |
| It was created by mistake and nothing was ever beneath it | `BusinessOrganizations_Delete` |

A move and a correction can leave the same parent today and a different history, so when the user says "change the parent", ask whether it really changed on a day or was always wrong.

- **`periodId`** comes from `parentPeriods` on `BusinessOrganizations_Get`. To cancel a move, pass the period the move opened, not the one before it. When the next move goes back to the same parent, that one is taken back too.
- **Everything beneath an organization moves with it.** To move only one, move its children first.
- **Ending works from the bottom up.** An organization cannot end while another is beneath it after that day. End or move those first, and cancel any move planned for later.
- **A parent must be in the tree for the whole period.** One with an end cannot take a child that has none.
- A change is checked on every later day too, so it can be refused because of a move already planned. The refusal names the day.
- **`BusinessOrganizations_Update` is a whole-record overwrite** of the name, code, description and label. Read the organization first and send back what should stay; an omitted `description` or `levelLabelId` is cleared.

## Level labels

`BusinessOrganizationLevelLabels_GetList` lists the active ones; pass `includeInactive: true` for all. One in use cannot be deleted: deactivate it, and the organizations that have it keep it. `BusinessOrganizationLevelLabels_Reorder` takes every label's id, inactive ones included.

## Tools by task

| Task | Tool |
| --- | --- |
| The hierarchy, today or on a day | `BusinessOrganizations_GetTree` |
| Find one by name or code, or list them flat | `BusinessOrganizations_GetList` (`includeEnded` for ended ones) |
| One organization: ancestors, children, every parent period | `BusinessOrganizations_Get` (UUID or key) |
| Who changed it, and from what to what | `BusinessOrganizations_GetActivities` (UUID or key; newest first, paged) |
| Create one beneath a parent | `BusinessOrganizations_Create` |
| Change its name, code, description or label | `BusinessOrganizations_Update` |
| Level labels | `BusinessOrganizationLevelLabels_GetList`, `BusinessOrganizationLevelLabels_Create`, `BusinessOrganizationLevelLabels_Update`, `BusinessOrganizationLevelLabels_Activate`, `BusinessOrganizationLevelLabels_Deactivate`, `BusinessOrganizationLevelLabels_Reorder`, `BusinessOrganizationLevelLabels_Delete` |

## Key rules

- Reads need the Business Organizations view permission; every change, labels included, needs the manage permission.
- A code is 2 to 10 letters and digits, unique among organizations. An ended organization keeps its code; deleting it or changing its code frees it.
- A 409 means someone else changed the tree at the same moment. Read it again and check the change still makes sense before retrying.
- The activity records a future move or end when it is entered, not on the day it takes effect.
