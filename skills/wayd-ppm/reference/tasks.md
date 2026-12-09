# Project tasks

A project needs an assigned lifecycle before it can hold tasks.

**Permissions.** Creating, deleting, moving and linking tasks, adding or removing dependencies, and changing any field but status and progress need the permission to update projects and delivery leadership on the project (see SKILL.md). A task's assignees need only the permission to change that task's `statusId` and `progress`, and the call is refused if it changes anything else, so patch just those two.

## Creating a task

1. Resolve `typeId`, `statusId`, and `priorityId` with `Tasks_GetTaskTypes`, `Tasks_GetTaskStatuses`, and `Tasks_GetTaskPriorities` (in parallel).
2. Choose `parentId` — **required**. Use the stage's id (from `Projects_GetProjectStages`) for a top-level task in that stage, or another task's id to nest it beneath that task.
3. Resolve assignees to employee ids (see Common patterns in SKILL.md).
4. Set the type-specific fields:
   - **Task**: `progress` is required (use `0` for new work); dates go in `plannedStart` and `plannedEnd`.
   - **Milestone**: `plannedDate` is required; omit `progress`, `plannedStart`, and `plannedEnd`.
5. To put it somewhere other than last among the parent's children, set `order` — its 1-based position.
6. Call `Tasks_CreateProjectTask`.

## Updating a task

**Use `Tasks_PatchProjectTask`**: send only the change as a JSON Patch, and every field it does not name keeps its value — e.g. `[{ "op": "add", "path": "/assigneeIds/-", "value": "<employeeId>" }]` to add an assignee, `[{ "op": "replace", "path": "/statusId", "value": <id from Tasks_GetTaskStatuses> }]` to change status. To remove an assignee, `replace` `/assigneeIds` with everyone who stays (read the task first). `Projects_PatchStage` patches a stage the same way; for stages see [lifecycles.md](lifecycles.md).

To replace the whole task, use `Tasks_UpdateProjectTask`, which overwrites every field: an omitted description, effort or date is cleared. An omitted `assigneeIds` leaves the assignees as they are; an empty list removes every assignee.

1. Read the task with `Tasks_GetProjectTask`.
2. Build the body from what you read, changing only what the user asked for:
   - `statusId` = `status.id`, `priorityId` = `priority.id`
   - `parentId` = `parentId` if set, otherwise `projectStageId` — required
   - `assigneeIds` = every `assignees[].id`
   - `progress` — required for a Task; omit for a Milestone
   - `name`, `description`, `plannedStart`, `plannedEnd`, `plannedDate`, `estimatedEffortHours` as read
3. Call `Tasks_UpdateProjectTask`. The task type cannot be changed.

## Moving a task

`Tasks_UpdateProjectTaskPlacement` moves a task — with its subtasks — under another parent, or reorders it among its siblings, and changes nothing else. Use it rather than an update whenever the position matters.

- `parentId`: a stage id (the task becomes top-level in that stage) or another task's id (it becomes that task's child). A milestone cannot be a parent, and a task cannot move under itself or one of its own subtasks.
- `order`: the 1-based position among the new parent's children (`Projects_GetProjectPlanTree` shows the current order). Omit it to place the task last.
- The path `id` and the body's `taskId` are both the task's UUID; the project takes a UUID or key.

Show the user where the task will land, then call.

## Deleting tasks and managing dependencies

- **Delete**: `Tasks_DeleteProjectTask`. Confirm with the user first.
- **Add a dependency** (finish-to-start): `Tasks_AddTaskDependency` with the predecessor's id as the path `id` and `{ predecessorId, successorId }` in the body. A dependency on a summary task applies to every task beneath it. It is refused when it would close a loop (the successor already leads back to the predecessor) or join a task to its own summary task or subtask; moving a task is refused when it would do the same. Report the refusal rather than retrying another way round.
- **Remove a dependency**: `Tasks_RemoveTaskDependency` with the predecessor's `id` and the `successorId`.
