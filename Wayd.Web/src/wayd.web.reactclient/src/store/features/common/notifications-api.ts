import {
  myNotificationsGetNotifications,
  myNotificationsGetUnreadCount,
  myNotificationsMarkAllRead,
  myNotificationsMarkRecordRead,
} from '@/src/services/api/my-notifications'
import {
  CursorPageOfNotificationDto,
  NotificationReason,
  UnreadNotificationCountDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'

/** A record whose notifications are marked read, as the list names it. */
export interface NotifiedRecordTarget {
  ownerType: string
  ownerId: string
}

/** What narrows the notification list; the infinite query follows each page's cursor. */
export interface GetMyNotificationsRequest {
  unreadOnly?: boolean
  /** Keeps only notifications told for at least one of these reasons; all when left out. */
  reasons?: NotificationReason[]
  pageSize: number
}

/** What narrows the unread count. */
export interface GetUnreadNotificationCountRequest {
  /** Counts only records unread for at least one of these reasons; all when left out. */
  reasons?: NotificationReason[]
}

/** How often the unread count is refreshed while the window has focus. */
export const UnreadCountPollingInterval = 60_000

/**
 * Every mark-read changes both the list and the count. Neither is patched in
 * place: the refetch is what drops an entry whose record the reader can no
 * longer see.
 */
const readStateTags = [
  QueryTags.MyNotifications,
  QueryTags.UnreadNotificationCount,
]

export const notificationsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    // Paged by cursor: each page starts after the last entry of the one
    // before, so an entry that moves to the top while the reader loads more is
    // neither repeated nor skipped.
    getMyNotifications: builder.infiniteQuery<
      CursorPageOfNotificationDto,
      GetMyNotificationsRequest,
      string | null
    >({
      infiniteQueryOptions: {
        initialPageParam: null,
        getNextPageParam: (lastPage) => lastPage.nextCursor ?? undefined,
      },
      queryFn: ({ queryArg, pageParam }) =>
        fromApi(() =>
          myNotificationsGetNotifications({
            unreadOnly: queryArg.unreadOnly,
            reason: queryArg.reasons,
            before: pageParam ?? undefined,
            pageSize: queryArg.pageSize,
          }),
        ),
      providesTags: [QueryTags.MyNotifications],
      // Dropped as soon as no list shows it, so reopening never flashes an
      // entry whose record the reader may no longer see.
      keepUnusedDataFor: 0,
    }),

    getUnreadNotificationCount: builder.query<
      UnreadNotificationCountDto,
      GetUnreadNotificationCountRequest | void
    >({
      queryFn: (request) =>
        fromApi(() =>
          myNotificationsGetUnreadCount(
            request?.reasons ? { reason: request.reasons } : undefined,
          ),
        ),
      providesTags: [QueryTags.UnreadNotificationCount],
    }),

    markRecordNotificationsRead: builder.mutation<null, NotifiedRecordTarget>({
      queryFn: ({ ownerType, ownerId }) =>
        fromApi(() => myNotificationsMarkRecordRead(ownerType, ownerId)),
      invalidatesTags: unlessRefused(readStateTags),
    }),

    markAllNotificationsRead: builder.mutation<null, void>({
      queryFn: () => fromApi(() => myNotificationsMarkAllRead()),
      invalidatesTags: unlessRefused(readStateTags),
    }),
  }),
})

export const {
  useGetMyNotificationsInfiniteQuery,
  useGetUnreadNotificationCountQuery,
  useMarkRecordNotificationsReadMutation,
  useMarkAllNotificationsReadMutation,
} = notificationsApi
