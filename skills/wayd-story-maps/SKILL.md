---
name: wayd-story-maps
description: Read before calling the Wayd MCP tools named StoryMaps_*. Guides agents working with Wayd Story Maps via the Wayd MCP server — reading, analyzing, creating, and managing a map's goals, steps, tasks, swim lanes, personas, checklists, and work item links. Use when finding or reading a story map, summarizing it, analyzing its scope, slicing or completeness, checking persona coverage or work item linkage, building one out, reorganizing it by reordering or moving cards between steps and lanes, or managing or deleting its parts.
---

# Wayd Story Maps

## Before any change

Confirm every change with the user before you make it. Before a call that creates, updates, tags, sets, moves, changes the status of, or deletes anything, tell the user what will happen — the record, what it will look like afterwards, and anything replaced or removed with it — and wait for their go-ahead. A request names the goal, not the details you worked out to reach it, and Wayd records are shared by everyone who plans from them, so the user approves the details. Reads need no confirmation.

When the user approves, do exactly what they approved. An option you offered that they did not take up — deleting a record you had just retired, say — stays undone unless they ask for it.

## Entity context

### Structure

A story map is a single document with a fixed hierarchy:

| Level | Description |
|---|---|
| **Goal** | A top-level user goal (backbone column group), ordered left to right |
| **Step** | A step within a goal (backbone column), ordered within its goal |
| **Task** | A story card under a step, placed in exactly one swim lane |

Each map also says who can see and change it:

- **Owners** (employee UUIDs, at least one) manage the map: its name and description, archiving, deletion, owners, editors, visibility and who can edit. `canManage` on the map says whether the user is one. The Story Maps Administer permission counts as owning every map, but only in Wayd's web app with admin access turned on, never through these tools.
- **Editors** (`editors`, employees, and `editorTeams`, teams) change its content. A team brings in its current members and those of its team of teams.
- **Visibility** — `Public` (anyone with the Story Maps View permission can see it) or `Private` (only owners and editors).
- **Edit access** — on a Public map, `AnyoneWhoCanView` (everyone who can see it can change its content) or `OwnersAndEditors`. A Private map is changed only by its owners and editors.
- `canEdit` on the map says whether the user can change its content: goals, steps, tasks, swim lanes, personas, checklists and work item links. When it is false, do not offer those changes — they will be refused. When `canManage` is false, do not offer the map-level changes either.

Two cross-cutting concepts:

- **Swim lanes** — horizontal release/iteration slices. Every map has a default lane (`isDefault: true`); lanes may carry descriptive `startDate`/`endDate`. A task's `swimLaneId` says which slice it belongs to.
- **Personas** — user types defined on the map. Goals, steps, and tasks each carry a `personaIds` list of tagged personas.

Tasks may also have:

- A **checklist** (`checklist` items with `isChecked` state, plus `checklistCompletedCount` / `checklistTotalCount` rollups)
- A **linked work item** (`linkedWorkItemId`, an unverified integer) — at most one task per map may link a given number

### Common patterns

- **`idOrKey`** — `StoryMaps_GetStoryMap` accepts either the UUID `id` or the integer `key`. All mutation tools require UUIDs — call `StoryMaps_GetStoryMap` first to resolve them.
- **Mutation shape** — map-level tools (`StoryMaps_UpdateStoryMap`, `StoryMaps_ChangeStoryMapOwner`, `StoryMaps_SetStoryMapEditors`, `StoryMaps_SetStoryMapVisibility`, `StoryMaps_SetStoryMapEditAccess`, `StoryMaps_ArchiveStoryMap`, `StoryMaps_DeleteStoryMap`) take the map as `id`. Every other mutation takes `storyMapId`, the target's id in the path (`goalId`, `stepId`, `taskId`, `swimLaneId`, `personaId`, `itemId`), and its fields inside `requestBody` — e.g. `StoryMaps_AddTask` is `{ storyMapId, requestBody: { stepId, title, swimLaneId? } }`.
- **One call gets everything** — `StoryMaps_GetStoryMap` returns the entire map (goals → steps → tasks, swim lanes, personas). Never loop over sub-entities; there are no per-goal/per-step read endpoints.
- **Archived maps** — the list excludes archived maps unless `includeArchived: true`. An archived map can be read and deleted, and its owners, editors, visibility and edit access can still change; its name, description and content cannot
- **Linked employee** — every story map change needs the user's account to be linked to an employee. When a call fails for that reason, say so: it is not something another tool can fix
- **Private maps** — a Private map the user is not on is missing from the list and reads as not found
- **Feature flag** — story maps are gated by the `StoryMaps` feature flag; if the instance has it disabled, neither the story map tools nor this skill is offered
- **Ordering** — `newOrder` values are zero-based positions among siblings
- **Persona tags: patch** — `StoryMaps_PatchGoalPersonas` / `StoryMaps_PatchStepPersonas` / `StoryMaps_PatchTaskPersonas` tag one more persona with `[{ "op": "add", "path": "/personaIds/-", "value": "<personaId>" }]` and keep the rest; to untag, `replace` `/personaIds` with the ids that stay
- **Persona sets replace** — otherwise `StoryMaps_SetGoalPersonas` / `StoryMaps_SetStepPersonas` / `StoryMaps_SetTaskPersonas` replace the full tag set; include every persona ID that should remain

## Instructions

### Navigating story maps

1. List story maps: `StoryMaps_GetStoryMaps` (pass `includeArchived: true` to include archived ones)
2. Get the full map: `StoryMaps_GetStoryMap` with `idOrKey`

### Analyzing a map

All analysis works off the single `StoryMaps_GetStoryMap` response:

- **Scope per slice** — group tasks by `swimLaneId` and join to `swimLanes` for lane names, order, and dates
- **Persona coverage** — resolve `personaIds` on goals/steps/tasks against the map's `personas` list; nodes with an empty list are untagged
- **Progress signals** — use `checklistCompletedCount` vs `checklistTotalCount` per task
- **Traceability** — tasks with `linkedWorkItemId` are tied to work items; a null value means the task is unlinked
- **Ordering** — goals, steps, tasks, swim lanes, and personas all carry an `order` field; sort by it when presenting the map

### Building a map

1. Create the map: `StoryMaps_CreateStoryMap` (`name`, optional `description`) — returns the new `id` and `key`. The user becomes its first owner. Optional: `visibility` (`Public` by default), `editAccess` (`AnyoneWhoCanView` by default), `ownerIds` for other owners, and `editorIds` and `editorTeamIds` (employee and team UUIDs). Confirm the visibility and edit access with the user: a Private map with no editors admits only its owners
2. Add goals: `StoryMaps_AddGoal` — a new goal is empty
3. Add each goal's steps: `StoryMaps_AddStep` (body: `goalId`, `name`)
4. Add tasks: `StoryMaps_AddTask` (body: `stepId`, `title`, optional `swimLaneId` — omit for the default lane)
5. Optionally add swim lanes (`StoryMaps_AddSwimLane`) and personas (`StoryMaps_AddPersona` — requires a hex `color`)

### Managing a map

- **Rename/describe** — `StoryMaps_UpdateStoryMap`, `StoryMaps_RenameGoal`, `StoryMaps_RenameStep`, `StoryMaps_UpdateTask`. `StoryMaps_UpdateTask` replaces both the title and the description, so resend the one that should stay
- **One task field** — `StoryMaps_RenameTask` (body: `title`) and `StoryMaps_SetTaskDescription` (body: `description`; `null` clears it) change only that field. Prefer them to `StoryMaps_UpdateTask` when only one changes, so a concurrent edit to the other is not reverted
- **Reorder** — `StoryMaps_ReorderGoal`, `StoryMaps_ReorderStep`, `StoryMaps_ReorderSwimLane`, `StoryMaps_ReorderPersona` (zero-based `newOrder`; the default swim lane always holds position 0, so other lanes start at 1)
- **Move** — `StoryMaps_MoveStep` (to another goal), `StoryMaps_MoveTask` (to a step + swim lane)
- **Swim lanes** — `StoryMaps_RenameSwimLane`, `StoryMaps_SetSwimLaneDates` (pass `null` to clear a date); the default lane can't be renamed, reordered, or removed
- **Personas** — `StoryMaps_UpdatePersona` replaces name, description, and `color` together, so resend the ones that should stay
- **Checklists** — `StoryMaps_AddChecklistItem`, `StoryMaps_RenameChecklistItem`, `StoryMaps_SetChecklistItemChecked`, `StoryMaps_RemoveChecklistItem`; `StoryMaps_PromoteChecklistItem` turns an item into a task in the same step, in the default swim lane
- **Work items** — `StoryMaps_LinkWorkItem` (integer `workItemId`), `StoryMaps_UnlinkWorkItem`. Wayd stores the number without checking it against any work item, and no tool turns a work item key into it, so link only a number the user gives you and say it is unverified
- **Owners** — `StoryMaps_ChangeStoryMapOwner` **replaces** the owners with `employeeIds` (employee UUIDs, at least one); send everyone who should stay. The user can remove themselves, and then can no longer manage the map
- **Editors** — `StoryMaps_SetStoryMapEditors` **replaces** both lists, `employeeIds` and `teamIds`; send the current ones to keep them, empty lists to remove all. `StoryMaps_GetEditorTeamMembers` lists who an editor team reaches
- **Who can see and edit** — `StoryMaps_SetStoryMapVisibility` (`Public` or `Private`) and `StoryMaps_SetStoryMapEditAccess` (`AnyoneWhoCanView` or `OwnersAndEditors`). Making a map Private, or removing an editor, disconnects anyone it no longer admits; say so before you do it

### Destructive operations

What each removes:

- `StoryMaps_DeleteStoryMap` — the whole map, permanently; prefer `StoryMaps_ArchiveStoryMap`
- `StoryMaps_DeleteGoal` — the goal, its steps, and their tasks
- `StoryMaps_DeleteStep` — the step and its tasks
- `StoryMaps_DeleteTask` — the task, with its checklist and work item link
- `StoryMaps_RemoveSwimLane` — the lane only; its tasks return to the default lane
- `StoryMaps_DeletePersona` — the persona, and its tag on every goal, step, and task

Before calling any of them:

1. Read the map with `StoryMaps_GetStoryMap`.
2. Tell the user exactly what will go, counted from that response — e.g. "Deleting goal *Checkout* removes 3 steps and 14 tasks, 5 of them linked to work items."
3. Get the user's explicit confirmation.
4. Call the tool.
5. Read the map again and confirm the removal matches what you stated; report any difference.
