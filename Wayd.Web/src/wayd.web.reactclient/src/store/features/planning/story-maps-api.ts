import {
  storyMapsAddChecklistItem,
  storyMapsAddGoal,
  storyMapsAddPersona,
  storyMapsAddStep,
  storyMapsAddSwimLane,
  storyMapsAddTask,
  storyMapsArchive,
  storyMapsCreate,
  storyMapsDelete,
  storyMapsDeleteGoal,
  storyMapsDeletePersona,
  storyMapsDeleteStep,
  storyMapsDeleteTask,
  storyMapsGet,
  storyMapsGetEditorTeamMembers,
  storyMapsGetList,
  storyMapsLinkWorkItem,
  storyMapsMoveStep,
  storyMapsMoveTask,
  storyMapsRemoveChecklistItem,
  storyMapsRemoveSwimLane,
  storyMapsRenameChecklistItem,
  storyMapsRenameGoal,
  storyMapsRenameStep,
  storyMapsRenameSwimLane,
  storyMapsRenameTask,
  storyMapsReorderGoal,
  storyMapsReorderPersona,
  storyMapsReorderStep,
  storyMapsReorderSwimLane,
  storyMapsSetChecklistItemChecked,
  storyMapsSetEditAccess,
  storyMapsSetEditors,
  storyMapsSetOwners,
  storyMapsSetStepPersonas,
  storyMapsSetSwimLaneDates,
  storyMapsSetTaskDescription,
  storyMapsSetTaskPersonas,
  storyMapsSetVisibility,
  storyMapsUnlinkWorkItem,
  storyMapsUpdate,
  storyMapsUpdatePersona,
} from '@/src/services/api/story-maps'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  AddChecklistItemRequest,
  AddGoalRequest,
  AddSwimLaneRequest,
  AddPersonaRequest,
  AddStepRequest,
  AddTaskRequest,
  CreateStoryMapRequest,
  EmployeeNavigationDto,
  LinkWorkItemRequest,
  MoveStepRequest,
  MoveTaskRequest,
  ObjectIdAndKey,
  RenameChecklistItemRequest,
  RenameGoalRequest,
  RenameStepRequest,
  RenameSwimLaneRequest,
  RenameTaskRequest,
  SetChecklistItemCheckedRequest,
  SetTaskDescriptionRequest,
  SetSwimLaneDatesRequest,
  SetStepPersonasRequest,
  SetTaskPersonasRequest,
  StoryMapDetailsDto,
  StoryMapEditAccess,
  StoryMapGoalDto,
  StoryMapSwimLaneDto,
  StoryMapListDto,
  StoryMapPersonaDto,
  StoryMapStepDto,
  StoryMapTaskDto,
  UpdatePersonaRequest,
  UpdateStoryMapRequest,
  Visibility,
} from '@/src/services/api/wayd.schemas'
import {
  applyMoveStep,
  applyMoveTask,
  applyRemoveSwimLane,
  findTaskInDraft,
  recountChecklist,
  reorderInPlace,
  tempId,
} from './story-map-patches'

export const storyMapsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getStoryMaps: builder.query<StoryMapListDto[], boolean | undefined>({
      queryFn: (includeArchived) =>
        fromApi(() =>
          storyMapsGetList({
            includeArchived: includeArchived,
          }),
        ),
      providesTags: () => [{ type: QueryTags.StoryMapList, id: 'LIST' }],
    }),

    getStoryMap: builder.query<StoryMapDetailsDto, string>({
      queryFn: (idOrKey: string) => fromApi(() => storyMapsGet(idOrKey)),
      providesTags: (result) => [{ type: QueryTags.StoryMap, id: result?.id }],
    }),

    createStoryMap: builder.mutation<ObjectIdAndKey, CreateStoryMapRequest>({
      queryFn: (request) => fromApi(() => storyMapsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    updateStoryMap: builder.mutation<
      null,
      { id: string; request: UpdateStoryMapRequest }
    >({
      queryFn: ({ id, request }) => fromApi(() => storyMapsUpdate(id, request)),
      invalidatesTags: unlessRefused((_r, { id }) => [
        { type: QueryTags.StoryMap, id },
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    archiveStoryMap: builder.mutation<null, { id: string }>({
      queryFn: ({ id }) => fromApi(() => storyMapsArchive(id)),
      invalidatesTags: unlessRefused((_r, { id }) => [
        { type: QueryTags.StoryMap, id },
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    deleteStoryMap: builder.mutation<null, { id: string }>({
      queryFn: ({ id }) => fromApi(() => storyMapsDelete(id)),
      // Only the list. Invalidating the single-map tag would make the detail page — still mounted
      // and subscribed while it navigates away — refetch the map that was just deleted and 404.
      invalidatesTags: unlessRefused([
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    // ---- Access: owners, editors, visibility and who can edit. Each changes
    // what the caller may do, so the map and the list refetch. ----

    getStoryMapEditorTeamMembers: builder.query<
      EmployeeNavigationDto[],
      { storyMapId: string; teamId: string }
    >({
      queryFn: ({ storyMapId, teamId }) =>
        fromApi(() => storyMapsGetEditorTeamMembers(storyMapId, teamId)),
      // Not the map's own tag, which every board edit invalidates: only a change of editors, here
      // or (through MapUpdated) by someone else, can change who a team brings in.
      providesTags: (_r, _e, { storyMapId }) => [
        { type: QueryTags.StoryMapEditorTeamMembers, id: storyMapId },
      ],
    }),

    setStoryMapOwners: builder.mutation<
      null,
      { id: string; employeeIds: string[] }
    >({
      queryFn: ({ id, employeeIds }) =>
        fromApi(() => storyMapsSetOwners(id, { employeeIds })),
      invalidatesTags: unlessRefused((_r, { id }) => [
        { type: QueryTags.StoryMap, id },
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    setStoryMapEditors: builder.mutation<
      null,
      { id: string; employeeIds: string[]; teamIds: string[] }
    >({
      queryFn: ({ id, employeeIds, teamIds }) =>
        fromApi(() => storyMapsSetEditors(id, { employeeIds, teamIds })),
      invalidatesTags: unlessRefused((_r, { id }) => [
        { type: QueryTags.StoryMap, id },
        { type: QueryTags.StoryMapList, id: 'LIST' },
        { type: QueryTags.StoryMapEditorTeamMembers, id },
      ]),
    }),

    setStoryMapVisibility: builder.mutation<
      null,
      { id: string; visibility: Visibility }
    >({
      queryFn: ({ id, visibility }) =>
        fromApi(() => storyMapsSetVisibility(id, { visibility })),
      invalidatesTags: unlessRefused((_r, { id }) => [
        { type: QueryTags.StoryMap, id },
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    setStoryMapEditAccess: builder.mutation<
      null,
      { id: string; editAccess: StoryMapEditAccess }
    >({
      queryFn: ({ id, editAccess }) =>
        fromApi(() => storyMapsSetEditAccess(id, { editAccess })),
      invalidatesTags: unlessRefused((_r, { id }) => [
        { type: QueryTags.StoryMap, id },
        { type: QueryTags.StoryMapList, id: 'LIST' },
      ]),
    }),

    // ---- Structural mutations (invalidate the single map; SignalR keeps other
    // clients current, and the local client refetches the map graph). ----

    addGoal: builder.mutation<
      StoryMapGoalDto,
      { storyMapId: string; request: AddGoalRequest }
    >({
      queryFn: ({ storyMapId, request }) =>
        fromApi(() => storyMapsAddGoal(storyMapId, request)),
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    addStep: builder.mutation<
      StoryMapStepDto,
      { storyMapId: string; request: AddStepRequest }
    >({
      queryFn: ({ storyMapId, request }) =>
        fromApi(() => storyMapsAddStep(storyMapId, request)),
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    addTask: builder.mutation<
      StoryMapTaskDto,
      { storyMapId: string; request: AddTaskRequest }
    >({
      queryFn: ({ storyMapId, request }) =>
        fromApi(() => storyMapsAddTask(storyMapId, request)),
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    renameGoal: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        goalId: string
        request: RenameGoalRequest
      }
    >({
      queryFn: ({ storyMapId, goalId, request }) =>
        fromApi(() => storyMapsRenameGoal(storyMapId, goalId, request)),
      // Patch the goal name in the cache up front so the rename shows instantly. Roll back on error.
      onQueryStarted: async (
        { storyMapKey, goalId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const goal = draft.goals.find((g) => g.id === goalId)
              if (goal) goal.name = request.name
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    deleteGoal: builder.mutation<
      null,
      { storyMapId: string; storyMapKey: string; goalId: string }
    >({
      queryFn: ({ storyMapId, goalId }) =>
        fromApi(() => storyMapsDeleteGoal(storyMapId, goalId)),
      onQueryStarted: async (
        { storyMapKey, goalId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              draft.goals = draft.goals.filter((g) => g.id !== goalId)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    reorderGoal: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        goalId: string
        newOrder: number
      }
    >({
      queryFn: ({ storyMapId, goalId, newOrder }) =>
        fromApi(() =>
          storyMapsReorderGoal(storyMapId, goalId, {
            newOrder,
          }),
        ),
      // Move and renumber contiguously so the board re-lays-out instantly; roll back on failure.
      onQueryStarted: async (
        { storyMapKey, goalId, newOrder },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              reorderInPlace(draft.goals, goalId, newOrder)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    reorderStep: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        stepId: string
        newOrder: number
      }
    >({
      queryFn: ({ storyMapId, stepId, newOrder }) =>
        fromApi(() =>
          storyMapsReorderStep(storyMapId, stepId, {
            newOrder,
          }),
        ),
      onQueryStarted: async (
        { storyMapKey, stepId, newOrder },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const goal = draft.goals.find((g) =>
                g.steps.some((s) => s.id === stepId),
              )
              if (goal) reorderInPlace(goal.steps, stepId, newOrder)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    moveStep: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        stepId: string
        request: MoveStepRequest
      }
    >({
      queryFn: ({ storyMapId, stepId, request }) =>
        fromApi(() => storyMapsMoveStep(storyMapId, stepId, request)),
      // Re-parent the step, then renumber both goals — the one it left and the one it joined.
      onQueryStarted: async (
        { storyMapKey, stepId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => applyMoveStep(draft, stepId, request),
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    reorderSwimLane: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        swimLaneId: string
        newOrder: number
      }
    >({
      queryFn: ({ storyMapId, swimLaneId, newOrder }) =>
        fromApi(() =>
          storyMapsReorderSwimLane(storyMapId, swimLaneId, {
            newOrder,
          }),
        ),
      onQueryStarted: async (
        { storyMapKey, swimLaneId, newOrder },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              reorderInPlace(draft.swimLanes, swimLaneId, newOrder)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    moveTask: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        request: MoveTaskRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, request }) =>
        fromApi(() => storyMapsMoveTask(storyMapId, taskId, request)),
      // There is no reorder endpoint for tasks — a same-cell reorder is a move whose step and lane
      // are unchanged. Order is scoped to a cell, so both the old and new cells are renumbered.
      onQueryStarted: async (
        { storyMapKey, taskId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => applyMoveTask(draft, taskId, request),
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    renameStep: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        stepId: string
        request: RenameStepRequest
      }
    >({
      queryFn: ({ storyMapId, stepId, request }) =>
        fromApi(() => storyMapsRenameStep(storyMapId, stepId, request)),
      onQueryStarted: async (
        { storyMapKey, stepId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              for (const goal of draft.goals) {
                const step = goal.steps.find((s) => s.id === stepId)
                if (step) {
                  step.name = request.name
                  break
                }
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    deleteStep: builder.mutation<
      null,
      { storyMapId: string; storyMapKey: string; stepId: string }
    >({
      queryFn: ({ storyMapId, stepId }) =>
        fromApi(() => storyMapsDeleteStep(storyMapId, stepId)),
      onQueryStarted: async (
        { storyMapKey, stepId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              for (const goal of draft.goals) {
                goal.steps = goal.steps.filter((s) => s.id !== stepId)
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    // Title and description have a mutation each rather than sharing the combined updateTask
    // endpoint. The board edits them from two places at once — the card renames inline while the
    // drawer edits notes — and sending both fields from either would revert the other's change.
    // updateTask itself is left on the API for consumers setting both together.

    renameTask: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        request: RenameTaskRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, request }) =>
        fromApi(() => storyMapsRenameTask(storyMapId, taskId, request)),
      onQueryStarted: async (
        { storyMapKey, taskId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              if (task) task.title = request.title
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    setTaskDescription: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        request: SetTaskDescriptionRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, request }) =>
        fromApi(() => storyMapsSetTaskDescription(storyMapId, taskId, request)),
      onQueryStarted: async (
        { storyMapKey, taskId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              if (task) task.description = request.description
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    deleteTask: builder.mutation<
      null,
      { storyMapId: string; storyMapKey: string; taskId: string }
    >({
      queryFn: ({ storyMapId, taskId }) =>
        fromApi(() => storyMapsDeleteTask(storyMapId, taskId)),
      onQueryStarted: async (
        { storyMapKey, taskId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              for (const goal of draft.goals) {
                for (const step of goal.steps) {
                  step.tasks = step.tasks.filter((t) => t.id !== taskId)
                }
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    setStepPersonas: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        stepId: string
        request: SetStepPersonasRequest
      }
    >({
      queryFn: ({ storyMapId, stepId, request }) =>
        fromApi(() => storyMapsSetStepPersonas(storyMapId, stepId, request)),
      // Retag up front so the dot fills on click without waiting for the round trip.
      onQueryStarted: async (
        { storyMapKey, stepId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              for (const goal of draft.goals) {
                const step = goal.steps.find((s) => s.id === stepId)
                if (step) {
                  step.personaIds = [...request.personaIds]
                  return
                }
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    setTaskPersonas: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        request: SetTaskPersonasRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, request }) =>
        fromApi(() => storyMapsSetTaskPersonas(storyMapId, taskId, request)),
      onQueryStarted: async (
        { storyMapKey, taskId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              for (const goal of draft.goals) {
                for (const step of goal.steps) {
                  const task = step.tasks.find((t) => t.id === taskId)
                  if (task) {
                    task.personaIds = [...request.personaIds]
                    return
                  }
                }
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    addSwimLane: builder.mutation<
      StoryMapSwimLaneDto,
      { storyMapId: string; request: AddSwimLaneRequest }
    >({
      queryFn: ({ storyMapId, request }) =>
        fromApi(() => storyMapsAddSwimLane(storyMapId, request)),
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    renameSwimLane: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        swimLaneId: string
        request: RenameSwimLaneRequest
      }
    >({
      queryFn: ({ storyMapId, swimLaneId, request }) =>
        fromApi(() => storyMapsRenameSwimLane(storyMapId, swimLaneId, request)),
      onQueryStarted: async (
        { storyMapKey, swimLaneId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const lane = draft.swimLanes.find((l) => l.id === swimLaneId)
              if (lane) lane.name = request.name
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    setSwimLaneDates: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        swimLaneId: string
        request: SetSwimLaneDatesRequest
      }
    >({
      queryFn: ({ storyMapId, swimLaneId, request }) =>
        fromApi(() =>
          storyMapsSetSwimLaneDates(storyMapId, swimLaneId, request),
        ),
      // Both dates are independently optional — clearing one sends undefined for it.
      onQueryStarted: async (
        { storyMapKey, swimLaneId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const lane = draft.swimLanes.find((l) => l.id === swimLaneId)
              if (lane) {
                lane.startDate = request.startDate
                lane.endDate = request.endDate
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    removeSwimLane: builder.mutation<
      number,
      { storyMapId: string; storyMapKey: string; swimLaneId: string }
    >({
      // Returns the number of tasks reassigned to the default lane.
      queryFn: ({ storyMapId, swimLaneId }) =>
        fromApi(() => storyMapsRemoveSwimLane(storyMapId, swimLaneId)),
      // Mirror what the domain does server-side — the lane goes, its tasks move to the default lane
      // — so the row disappears without its tasks flickering away with it.
      onQueryStarted: async (
        { storyMapKey, swimLaneId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => applyRemoveSwimLane(draft, swimLaneId),
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    // ---- Task checklist. The task's `checklist` array and its two denormalized counts are patched
    // together, so the drawer's list and the card's badge never disagree mid-flight. ----

    addChecklistItem: builder.mutation<
      StoryMapTaskDto,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        request: AddChecklistItemRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, request }) =>
        fromApi(() => storyMapsAddChecklistItem(storyMapId, taskId, request)),
      // Insert under a temporary id so the row appears as soon as the user presses Enter, then swap
      // in the server's real id — checking or deleting the row before it resolves would otherwise
      // send a temp id the server has never seen.
      onQueryStarted: async (
        { storyMapKey, taskId, request },
        { dispatch, queryFulfilled },
      ) => {
        const itemTempId = tempId()
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              if (!task) return
              const nextOrder = task.checklist.length
                ? Math.max(...task.checklist.map((i) => i.order)) + 1
                : 0
              task.checklist.push({
                id: itemTempId,
                name: request.name,
                isChecked: false,
                order: nextOrder,
              })
              recountChecklist(task)
            },
          ),
        )
        try {
          const { data: updated } = await queryFulfilled
          dispatch(
            storyMapsApi.util.updateQueryData(
              'getStoryMap',
              storyMapKey,
              (draft) => {
                const task = findTaskInDraft(draft, taskId)
                if (!task) return
                // The command returns the whole task, so take its checklist as authoritative rather
                // than guessing which server id belongs to the temporary row.
                task.checklist = [...updated.checklist]
                recountChecklist(task)
              },
            ),
          )
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    renameChecklistItem: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        itemId: string
        request: RenameChecklistItemRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, itemId, request }) =>
        fromApi(() =>
          storyMapsRenameChecklistItem(storyMapId, taskId, itemId, request),
        ),
      onQueryStarted: async (
        { storyMapKey, taskId, itemId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const item = findTaskInDraft(draft, taskId)?.checklist.find(
                (i) => i.id === itemId,
              )
              if (item) item.name = request.name
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    setChecklistItemChecked: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        itemId: string
        request: SetChecklistItemCheckedRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, itemId, request }) =>
        fromApi(() =>
          storyMapsSetChecklistItemChecked(storyMapId, taskId, itemId, request),
        ),
      // The checkbox must fill on click, not a round trip later.
      onQueryStarted: async (
        { storyMapKey, taskId, itemId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              const item = task?.checklist.find((i) => i.id === itemId)
              if (!task || !item) return
              item.isChecked = request.isChecked
              recountChecklist(task)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    removeChecklistItem: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        itemId: string
      }
    >({
      queryFn: ({ storyMapId, taskId, itemId }) =>
        fromApi(() => storyMapsRemoveChecklistItem(storyMapId, taskId, itemId)),
      onQueryStarted: async (
        { storyMapKey, taskId, itemId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              if (!task) return
              task.checklist = task.checklist.filter((i) => i.id !== itemId)
              // Order is contiguous server-side, so close the gap the removal left.
              task.checklist
                .sort((a, b) => a.order - b.order)
                .forEach((item, index) => {
                  item.order = index
                })
              recountChecklist(task)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    // ---- Linked work item ----

    linkWorkItem: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        taskId: string
        request: LinkWorkItemRequest
      }
    >({
      queryFn: ({ storyMapId, taskId, request }) =>
        fromApi(() => storyMapsLinkWorkItem(storyMapId, taskId, request)),
      onQueryStarted: async (
        { storyMapKey, taskId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              if (task) task.linkedWorkItemId = request.workItemId
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    unlinkWorkItem: builder.mutation<
      null,
      { storyMapId: string; storyMapKey: string; taskId: string }
    >({
      queryFn: ({ storyMapId, taskId }) =>
        fromApi(() => storyMapsUnlinkWorkItem(storyMapId, taskId)),
      onQueryStarted: async (
        { storyMapKey, taskId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const task = findTaskInDraft(draft, taskId)
              if (task) task.linkedWorkItemId = undefined
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    addPersona: builder.mutation<
      StoryMapPersonaDto,
      { storyMapId: string; storyMapKey: string; request: AddPersonaRequest }
    >({
      queryFn: ({ storyMapId, request }) =>
        fromApi(() => storyMapsAddPersona(storyMapId, request)),
      // Insert the persona into the cached map up front so the chip appears instantly, then swap the
      // temporary entry for the server's real one when the request resolves (unless the server
      // refused it, the invalidatesTags refetch reconciles concurrent SignalR edits). Roll back on
      // failure.
      onQueryStarted: async (
        { storyMapKey, request },
        { dispatch, queryFulfilled },
      ) => {
        const personaTempId = tempId()
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              // New personas land at the end; the user can drag to reorder afterwards.
              const nextOrder = draft.personas.length
                ? Math.max(...draft.personas.map((p) => p.order)) + 1
                : 0
              draft.personas.push({
                id: personaTempId,
                name: request.name,
                description: request.description,
                color: request.color,
                order: nextOrder,
              })
            },
          ),
        )
        try {
          const { data: created } = await queryFulfilled
          dispatch(
            storyMapsApi.util.updateQueryData(
              'getStoryMap',
              storyMapKey,
              (draft) => {
                const temp = draft.personas.find((p) => p.id === personaTempId)
                if (temp) {
                  temp.id = created.id
                  temp.name = created.name
                  temp.description = created.description
                  temp.color = created.color
                  temp.order = created.order
                }
              },
            ),
          )
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    updatePersona: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        personaId: string
        request: UpdatePersonaRequest
      }
    >({
      queryFn: ({ storyMapId, personaId, request }) =>
        fromApi(() => storyMapsUpdatePersona(storyMapId, personaId, request)),
      // Patch the persona in the cached map up front so the edit shows immediately. Roll back on
      // failure; unless the server refused it, the invalidatesTags refetch reconciles concurrent edits.
      onQueryStarted: async (
        { storyMapKey, personaId, request },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              const persona = draft.personas.find((p) => p.id === personaId)
              if (persona) {
                persona.name = request.name
                persona.description = request.description
                persona.color = request.color
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    deletePersona: builder.mutation<
      number,
      { storyMapId: string; storyMapKey: string; personaId: string }
    >({
      queryFn: ({ storyMapId, personaId }) =>
        fromApi(() => storyMapsDeletePersona(storyMapId, personaId)),
      // Remove the persona from the cached map (and strip its tag from every node) up front. Roll
      // back on failure; unless the server refused it, the invalidatesTags refetch reconciles the graph.
      onQueryStarted: async (
        { storyMapKey, personaId },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              draft.personas = draft.personas.filter((p) => p.id !== personaId)
              const strip = (ids: string[]) =>
                ids.filter((id) => id !== personaId)
              for (const goal of draft.goals) {
                goal.personaIds = strip(goal.personaIds)
                for (const step of goal.steps) {
                  step.personaIds = strip(step.personaIds)
                  for (const task of step.tasks) {
                    task.personaIds = strip(task.personaIds)
                  }
                }
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),

    reorderPersona: builder.mutation<
      null,
      {
        storyMapId: string
        storyMapKey: string
        personaId: string
        newOrder: number
      }
    >({
      queryFn: ({ storyMapId, personaId, newOrder }) =>
        fromApi(() =>
          storyMapsReorderPersona(storyMapId, personaId, {
            newOrder,
          }),
        ),
      // Move the persona to its new position and renumber contiguously in the cache so the filter
      // bar and manage list reflect the new order instantly. Roll back on failure.
      onQueryStarted: async (
        { storyMapKey, personaId, newOrder },
        { dispatch, queryFulfilled },
      ) => {
        const patchResult = dispatch(
          storyMapsApi.util.updateQueryData(
            'getStoryMap',
            storyMapKey,
            (draft) => {
              reorderInPlace(draft.personas, personaId, newOrder)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((_r, { storyMapId }) => [
        { type: QueryTags.StoryMap, id: storyMapId },
      ]),
    }),
  }),
})

export const {
  useGetStoryMapsQuery,
  useGetStoryMapQuery,
  useCreateStoryMapMutation,
  useUpdateStoryMapMutation,
  useArchiveStoryMapMutation,
  useDeleteStoryMapMutation,
  useGetStoryMapEditorTeamMembersQuery,
  useSetStoryMapOwnersMutation,
  useSetStoryMapEditorsMutation,
  useSetStoryMapVisibilityMutation,
  useSetStoryMapEditAccessMutation,
  useAddGoalMutation,
  useReorderGoalMutation,
  useReorderStepMutation,
  useMoveStepMutation,
  useMoveTaskMutation,
  useReorderSwimLaneMutation,
  useRenameGoalMutation,
  useDeleteGoalMutation,
  useAddStepMutation,
  useRenameStepMutation,
  useDeleteStepMutation,
  useAddTaskMutation,
  useRenameTaskMutation,
  useSetTaskDescriptionMutation,
  useDeleteTaskMutation,
  useSetStepPersonasMutation,
  useSetTaskPersonasMutation,
  useAddChecklistItemMutation,
  useRenameChecklistItemMutation,
  useSetChecklistItemCheckedMutation,
  useRemoveChecklistItemMutation,
  useLinkWorkItemMutation,
  useUnlinkWorkItemMutation,
  useAddSwimLaneMutation,
  useRenameSwimLaneMutation,
  useSetSwimLaneDatesMutation,
  useRemoveSwimLaneMutation,
  useAddPersonaMutation,
  useUpdatePersonaMutation,
  useDeletePersonaMutation,
  useReorderPersonaMutation,
} = storyMapsApi
