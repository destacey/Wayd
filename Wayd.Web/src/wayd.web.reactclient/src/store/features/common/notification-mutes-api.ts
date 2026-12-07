import {
  myNotificationMutesGetMutedRecords,
  myNotificationMutesGetReasonMutes,
  myNotificationMutesGetRecordMuteStatus,
  myNotificationMutesMuteReason,
  myNotificationMutesMuteRecord,
  myNotificationMutesUnmuteReason,
  myNotificationMutesUnmuteRecord,
} from '@/src/services/api/my-notification-mutes'
import {
  MuteRecordResponse,
  NotificationReason,
  PagedResponseOfMutedRecordDto,
  ReasonMuteDto,
  RecordMuteStatusDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

/** A record muted or unmuted, as the API names it. */
export interface MuteTarget {
  ownerType: string
  ownerId: string
}

/** How many muted records each page of the list loads. */
export const MutedRecordsPageSize = 25

const statusTag = ({ ownerType, ownerId }: MuteTarget) => ({
  type: QueryTags.RecordMuteStatus,
  id: `${ownerType}:${ownerId}`,
})

export const notificationMutesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getRecordMuteStatus: builder.query<RecordMuteStatusDto, MuteTarget>({
      queryFn: ({ ownerType, ownerId }) =>
        fromApi(() =>
          myNotificationMutesGetRecordMuteStatus(ownerType, ownerId),
        ),
      providesTags: (result, error, target) => [statusTag(target)],
    }),

    getMutedRecords: builder.infiniteQuery<
      PagedResponseOfMutedRecordDto,
      void,
      number
    >({
      infiniteQueryOptions: {
        initialPageParam: 1,
        getNextPageParam: (lastPage) =>
          lastPage.hasNextPage ? lastPage.pageNumber + 1 : undefined,
      },
      queryFn: ({ pageParam }) =>
        fromApi(() =>
          myNotificationMutesGetMutedRecords({
            page: pageParam,
            pageSize: MutedRecordsPageSize,
          }),
        ),
      providesTags: [QueryTags.MyMutes],
    }),

    getReasonMutes: builder.query<ReasonMuteDto[], void>({
      queryFn: () => fromApi(() => myNotificationMutesGetReasonMutes()),
      providesTags: [QueryTags.MyMutes],
    }),

    muteRecord: builder.mutation<MuteRecordResponse, MuteTarget>({
      queryFn: ({ ownerType, ownerId }) =>
        fromApi(() => myNotificationMutesMuteRecord(ownerType, ownerId)),
      // Show the new state as soon as the request starts, so a second click
      // acts on what the person sees. Rolled back on failure.
      onQueryStarted: async (target, { dispatch, queryFulfilled }) => {
        const patch = dispatch(
          notificationMutesApi.util.updateQueryData(
            'getRecordMuteStatus',
            target,
            (draft) => {
              draft.isMuted = true
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patch.undo()
        }
      },
      // Muting also marks the record's notifications read, so the list and the
      // count change with it.
      invalidatesTags: unlessRefused((result, target) => [
        statusTag(target),
        QueryTags.MyMutes,
        QueryTags.MyFollows,
        QueryTags.FollowedRecord,
        QueryTags.MyNotifications,
        QueryTags.UnreadNotificationCount,
      ]),
    }),

    unmuteRecord: builder.mutation<null, MuteTarget>({
      queryFn: ({ ownerType, ownerId }) =>
        fromApi(() => myNotificationMutesUnmuteRecord(ownerType, ownerId)),
      onQueryStarted: async (target, { dispatch, queryFulfilled }) => {
        const patch = dispatch(
          notificationMutesApi.util.updateQueryData(
            'getRecordMuteStatus',
            target,
            (draft) => {
              draft.isMuted = false
              draft.mutedOn = undefined
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patch.undo()
        }
      },
      invalidatesTags: unlessRefused((result, target) => [
        statusTag(target),
        QueryTags.MyMutes,
        QueryTags.MyFollows,
        QueryTags.FollowedRecord,
      ]),
    }),

    muteReason: builder.mutation<null, NotificationReason>({
      queryFn: (reason) => fromApi(() => myNotificationMutesMuteReason(reason)),
      // Flips the reason's switch as soon as the request starts, so it does not
      // snap back while the list refetches. Rolled back on failure.
      onQueryStarted: async (reason, { dispatch, queryFulfilled }) => {
        const patch = dispatch(
          notificationMutesApi.util.updateQueryData(
            'getReasonMutes',
            undefined,
            (draft) => {
              const mute = draft.find((m) => m.reason === reason)
              if (mute) mute.isMuted = true
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patch.undo()
        }
      },
      invalidatesTags: unlessRefused([QueryTags.MyMutes]),
    }),

    unmuteReason: builder.mutation<null, NotificationReason>({
      queryFn: (reason) =>
        fromApi(() => myNotificationMutesUnmuteReason(reason)),
      onQueryStarted: async (reason, { dispatch, queryFulfilled }) => {
        const patch = dispatch(
          notificationMutesApi.util.updateQueryData(
            'getReasonMutes',
            undefined,
            (draft) => {
              const mute = draft.find((m) => m.reason === reason)
              if (mute) {
                mute.isMuted = false
                mute.mutedOn = undefined
              }
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patch.undo()
        }
      },
      invalidatesTags: unlessRefused([QueryTags.MyMutes]),
    }),
  }),
})

export const {
  useGetRecordMuteStatusQuery,
  useGetMutedRecordsInfiniteQuery,
  useGetReasonMutesQuery,
  useMuteRecordMutation,
  useUnmuteRecordMutation,
  useMuteReasonMutation,
  useUnmuteReasonMutation,
} = notificationMutesApi
