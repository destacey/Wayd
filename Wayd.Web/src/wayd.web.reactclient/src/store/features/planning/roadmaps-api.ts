import {
  CreateRoadmapActivityRequest,
  CreateRoadmapMilestoneRequest,
  CreateRoadmapTimeboxRequest,
  ObjectIdAndKey,
  UpdateRoadmapActivityPlacementRequest,
  RoadmapActivityListDto,
  RoadmapItemDetailsDto,
  RoadmapItemListDto,
  RoadmapMilestoneListDto,
  RoadmapTimeboxListDto,
  UpdateRoadmapActivityDatesRequest,
  UpdateRoadmapActivityRequest,
  UpdateRoadmapMilestoneDatesRequest,
  UpdateRoadmapMilestoneRequest,
  UpdateRoadmapTimeboxDatesRequest,
  UpdateRoadmapTimeboxRequest,
} from '@/src/services/api/wayd.schemas'
import {
  CopyRoadmapRequest,
  CreateRoadmapRequest,
  JsonPatchOperation,
  RoadmapDetailsDto,
  RoadmapListDto,
  RoadmapState,
  UpdateRoadmapColorsRequest,
  UpdateRoadmapRequest,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  roadmapsActivate,
  roadmapsArchive,
  roadmapsCopy,
  roadmapsCreate,
  roadmapsCreateItem,
  roadmapsDelete,
  roadmapsDeleteItem,
  roadmapsGetActivities,
  roadmapsGetItem,
  roadmapsGetItems,
  roadmapsGetRoadmap,
  roadmapsGetRoadmaps,
  roadmapsGetStateOptions,
  roadmapsGetVisibilityOptions,
  roadmapsPatchRoadmapItem,
  roadmapsUpdate,
  roadmapsUpdateActivityPlacement,
  roadmapsUpdateColors,
  roadmapsUpdateItem,
  roadmapsUpdateItemDates,
} from '@/src/services/api/roadmaps'
import { OptionModel } from '@/src/components/types'

export const ROADMAP_STATE = {
  Active: 1,
  Archived: 2,
} as const

// Walks the roadmap-items tree (children live under activities) and mutates
// the item whose id matches the date-update request.
function applyOptimisticDates(
  items: RoadmapItemListDto[] | undefined,
  request:
    | UpdateRoadmapActivityDatesRequest
    | UpdateRoadmapMilestoneDatesRequest
    | UpdateRoadmapTimeboxDatesRequest,
): boolean {
  if (!items) return false
  for (const item of items) {
    if (item.id === request.itemId) {
      if ('date' in request && request.date !== undefined) {
        ;(item as RoadmapMilestoneListDto).date = request.date
      }
      if ('start' in request && request.start !== undefined) {
        ;(item as RoadmapActivityListDto | RoadmapTimeboxListDto).start =
          request.start
      }
      if ('end' in request && request.end !== undefined) {
        ;(item as RoadmapActivityListDto | RoadmapTimeboxListDto).end =
          request.end
      }
      return true
    }
    const activity = item as RoadmapActivityListDto
    if (activity.children && applyOptimisticDates(activity.children, request)) {
      return true
    }
  }
  return false
}

export const roadmapApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getRoadmaps: builder.query<
      RoadmapListDto[],
      { state?: RoadmapState[]; ownedByMe?: boolean } | undefined
    >({
      queryFn: (request = undefined) =>
        fromApi(() =>
          roadmapsGetRoadmaps({
            state:
              (request?.state?.length ?? 0) > 0 ? request!.state : undefined,
            ownedByMe: request?.ownedByMe,
          }),
        ),
      providesTags: () => [{ type: QueryTags.Roadmap, id: 'LIST' }],
    }),
    getRoadmap: builder.query<RoadmapDetailsDto, string>({
      queryFn: (idOrKey: string) => fromApi(() => roadmapsGetRoadmap(idOrKey)),
      providesTags: (result) => [{ type: QueryTags.Roadmap, id: result?.key }],
    }),
    createRoadmap: builder.mutation<ObjectIdAndKey, CreateRoadmapRequest>({
      queryFn: (request) => fromApi(() => roadmapsCreate(request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
      ]),
    }),
    copyRoadmap: builder.mutation<ObjectIdAndKey, CopyRoadmapRequest>({
      queryFn: (request) => fromApi(() => roadmapsCopy(request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
      ]),
    }),
    updateRoadmap: builder.mutation<
      void,
      {
        request: UpdateRoadmapRequest
        cacheKey: number
      }
    >({
      queryFn: (mutationRequest) =>
        fromApi(() =>
          roadmapsUpdate(mutationRequest.request.id, mutationRequest.request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
        { type: QueryTags.Roadmap, id: arg.cacheKey },
      ]),
    }),
    updateRoadmapColors: builder.mutation<
      void,
      {
        roadmapId: string
        request: UpdateRoadmapColorsRequest
        cacheKey: number
      }
    >({
      queryFn: ({ roadmapId, request }) =>
        fromApi(() => roadmapsUpdateColors(roadmapId, request)),
      invalidatesTags: unlessRefused((result, { cacheKey }) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
        { type: QueryTags.Roadmap, id: cacheKey },
      ]),
    }),
    deleteRoadmap: builder.mutation<void, string>({
      queryFn: (roadmapId) => fromApi(() => roadmapsDelete(roadmapId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
      ]),
    }),
    getRoadmapItems: builder.query<RoadmapItemListDto[], string>({
      queryFn: (roadmapId: string) =>
        fromApi(() => roadmapsGetItems(roadmapId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.RoadmapItem, id: arg },
      ],
    }),
    getRoadmapItem: builder.query<
      RoadmapItemDetailsDto,
      { roadmapId: string; itemId: string }
    >({
      queryFn: (request) =>
        fromApi(() => roadmapsGetItem(request.roadmapId, request.itemId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.itemId },
      ],
    }),
    getRoadmapActivities: builder.query<RoadmapActivityListDto[], string>({
      queryFn: (roadmapId: string) =>
        fromApi(() => roadmapsGetActivities(roadmapId)),
      providesTags: (result, error, arg) => [
        { type: QueryTags.RoadmapItem, id: arg },
      ],
    }),
    createRoadmapItem: builder.mutation<
      string,
      | CreateRoadmapActivityRequest
      | CreateRoadmapMilestoneRequest
      | CreateRoadmapTimeboxRequest
    >({
      queryFn: (request) =>
        fromApi(() => roadmapsCreateItem(request.roadmapId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.roadmapId },
      ]),
    }),
    updateRoadmapItem: builder.mutation<
      void,
      | UpdateRoadmapActivityRequest
      | UpdateRoadmapMilestoneRequest
      | UpdateRoadmapTimeboxRequest
    >({
      queryFn: (mutationRequest) =>
        fromApi(() =>
          roadmapsUpdateItem(
            mutationRequest.roadmapId,
            mutationRequest.itemId,
            mutationRequest,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.roadmapId },
        { type: QueryTags.RoadmapItem, id: arg.itemId },
      ]),
    }),
    patchRoadmapItem: builder.mutation<
      void,
      {
        roadmapId: string
        itemId: string
        patchOperations: JsonPatchOperation[]
      }
    >({
      queryFn: ({ roadmapId, itemId, patchOperations }) =>
        fromApi(() =>
          roadmapsPatchRoadmapItem(roadmapId, itemId, patchOperations),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.roadmapId },
        { type: QueryTags.RoadmapItem, id: arg.itemId },
      ]),
    }),
    updateRoadmapItemDates: builder.mutation<
      void,
      | UpdateRoadmapActivityDatesRequest
      | UpdateRoadmapMilestoneDatesRequest
      | UpdateRoadmapTimeboxDatesRequest
    >({
      queryFn: (mutationRequest) =>
        fromApi(() =>
          roadmapsUpdateItemDates(
            mutationRequest.roadmapId,
            mutationRequest.itemId,
            mutationRequest,
          ),
        ),
      // Patch the getRoadmapItems cache up front so consumers (e.g. the timeline)
      // see the new dates immediately, before the refetch lands. Otherwise the
      // dragged item visibly snaps back to its original position and then to the
      // new one once the refetch returns. Roll back on failure.
      onQueryStarted: async (arg, { dispatch, queryFulfilled }) => {
        const patchResult = dispatch(
          roadmapApi.util.updateQueryData(
            'getRoadmapItems',
            arg.roadmapId,
            (draft) => {
              applyOptimisticDates(draft, arg)
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patchResult.undo()
        }
      },
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.roadmapId },
        { type: QueryTags.RoadmapItem, id: arg.itemId },
      ]),
    }),
    updateRoadmapActivityPlacement: builder.mutation<
      void,
      {
        request: UpdateRoadmapActivityPlacementRequest
      }
    >({
      queryFn: (mutationRequest) =>
        fromApi(() =>
          roadmapsUpdateActivityPlacement(
            mutationRequest.request.roadmapId,
            mutationRequest.request.itemId,
            mutationRequest.request,
          ),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.request.roadmapId },
        { type: QueryTags.RoadmapItem, id: arg.request.itemId },
      ]),
    }),
    deleteRoadmapItem: builder.mutation<
      void,
      {
        roadmapId: string
        itemId: string
      }
    >({
      queryFn: (request) =>
        fromApi(() => roadmapsDeleteItem(request.roadmapId, request.itemId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.RoadmapItem, id: arg.roadmapId },
        { type: QueryTags.RoadmapItem, id: arg.itemId },
      ]),
    }),
    archiveRoadmap: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => roadmapsArchive(id)),
      invalidatesTags: unlessRefused((result, { cacheKey }) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
        { type: QueryTags.Roadmap, id: cacheKey },
      ]),
    }),
    activateRoadmap: builder.mutation<void, { id: string; cacheKey: number }>({
      queryFn: ({ id }) => fromApi(() => roadmapsActivate(id)),
      invalidatesTags: unlessRefused((result, { cacheKey }) => [
        { type: QueryTags.Roadmap, id: 'LIST' },
        { type: QueryTags.Roadmap, id: cacheKey },
      ]),
    }),
    getRoadmapStateOptions: builder.query<OptionModel<RoadmapState>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const states = await roadmapsGetStateOptions()
          const data: OptionModel<RoadmapState>[] = states
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.code,
              label: s.name,
            }))
          return data
        }),
      providesTags: () => [QueryTags.RoadmapState],
    }),
    getVisibilityOptions: builder.query<OptionModel<number>[], void>({
      queryFn: () =>
        fromApi(async () => {
          const visibilities = await roadmapsGetVisibilityOptions()
          const data: OptionModel<number>[] = visibilities
            .sort((a, b) => a.order - b.order)
            .map((s) => ({
              value: s.id,
              label: s.name,
            }))
          return data
        }),
      providesTags: () => [QueryTags.RoadmapVisibility],
    }),
  }),
})

export const {
  useGetRoadmapsQuery,
  useGetRoadmapQuery,
  useCreateRoadmapMutation,
  useCopyRoadmapMutation,
  useUpdateRoadmapMutation,
  useUpdateRoadmapColorsMutation,
  useDeleteRoadmapMutation,
  useArchiveRoadmapMutation,
  useActivateRoadmapMutation,
  useGetRoadmapItemsQuery,
  useGetRoadmapItemQuery,
  useGetRoadmapActivitiesQuery,
  useCreateRoadmapItemMutation,
  useUpdateRoadmapItemMutation,
  usePatchRoadmapItemMutation,
  useUpdateRoadmapItemDatesMutation,
  useUpdateRoadmapActivityPlacementMutation,
  useDeleteRoadmapItemMutation,
  useGetRoadmapStateOptionsQuery,
  useGetVisibilityOptionsQuery,
} = roadmapApi
