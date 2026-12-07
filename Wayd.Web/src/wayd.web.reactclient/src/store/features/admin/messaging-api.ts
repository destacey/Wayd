import { toInstant } from '@/src/utils/instant'
import {
  DeadLetterMessageDetailsResponse,
  MessagingCountsResponse,
  PagedResponseOfDeadLetterMessageResponse,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'
import {
  messagingDiscardDeadLetters,
  messagingGetCounts,
  messagingGetDeadLetterById,
  messagingGetDeadLetters,
  messagingReplayDeadLetters,
} from '@/src/services/api/messaging'

export interface GetDeadLettersRequest {
  messageType?: string
  exceptionType?: string
  from?: Date
  to?: Date
  /** 1-based. */
  page?: number
  pageSize?: number
}

export const messagingApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getMessagingCounts: builder.query<MessagingCountsResponse, void>({
      queryFn: () => fromApi(() => messagingGetCounts()),
      providesTags: [QueryTags.MessagingCounts],
    }),
    getDeadLetters: builder.query<
      PagedResponseOfDeadLetterMessageResponse,
      GetDeadLettersRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          messagingGetDeadLetters({
            messageType: request.messageType,
            exceptionType: request.exceptionType,
            from: request.from ? toInstant(request.from) : undefined,
            to: request.to ? toInstant(request.to) : undefined,
            page: request.page,
            pageSize: request.pageSize,
          }),
        ),
      providesTags: (result) => [
        QueryTags.DeadLetterMessage,
        ...(result?.items?.map(({ id }) => ({
          type: QueryTags.DeadLetterMessage,
          id,
        })) ?? []),
      ],
    }),
    getDeadLetterById: builder.query<DeadLetterMessageDetailsResponse, string>({
      queryFn: (id) => fromApi(() => messagingGetDeadLetterById(id)),
      providesTags: (result, error, id) => [
        { type: QueryTags.DeadLetterMessage, id },
      ],
    }),
    replayDeadLetters: builder.mutation<void, string[]>({
      queryFn: (ids) => fromApi(() => messagingReplayDeadLetters({ ids })),
      invalidatesTags: unlessRefused([
        QueryTags.DeadLetterMessage,
        QueryTags.MessagingCounts,
      ]),
    }),
    discardDeadLetters: builder.mutation<void, string[]>({
      queryFn: (ids) => fromApi(() => messagingDiscardDeadLetters({ ids })),
      invalidatesTags: unlessRefused([
        QueryTags.DeadLetterMessage,
        QueryTags.MessagingCounts,
      ]),
    }),
  }),
})

export const {
  useGetMessagingCountsQuery,
  useGetDeadLettersQuery,
  useGetDeadLetterByIdQuery,
  useReplayDeadLettersMutation,
  useDiscardDeadLettersMutation,
} = messagingApi
