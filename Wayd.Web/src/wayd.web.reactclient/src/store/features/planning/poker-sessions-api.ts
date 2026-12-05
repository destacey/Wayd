import type { ThunkDispatch, UnknownAction } from '@reduxjs/toolkit'
import {
  pokerSessionsAddRound,
  pokerSessionsComplete,
  pokerSessionsCreate,
  pokerSessionsDelete,
  pokerSessionsFocusRound,
  pokerSessionsGetInvitedTeamMembers,
  pokerSessionsGetList,
  pokerSessionsGetSession,
  pokerSessionsJoin,
  pokerSessionsPublishRound,
  pokerSessionsPublishRounds,
  pokerSessionsRemoveRound,
  pokerSessionsResetRound,
  pokerSessionsRevealRound,
  pokerSessionsSetConsensus,
  pokerSessionsSetFacilitators,
  pokerSessionsSetInvitees,
  pokerSessionsSetVisibility,
  pokerSessionsSetVoting,
  pokerSessionsSubmitVote,
  pokerSessionsUpdate,
  pokerSessionsUpdateRoundDescription,
  pokerSessionsUpdateRoundLabel,
  pokerSessionsWithdrawVote,
} from '@/src/services/api/poker-sessions'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  AddPokerRoundRequest,
  CreatePokerSessionRequest,
  EmployeeNavigationDto,
  ObjectIdAndKey,
  PokerRoundDto,
  PokerSessionDetailsDto,
  PokerSessionHostKind,
  PokerSessionListDto,
  PokerSessionMemberDto,
  PokerSessionStatus,
  SetConsensusRequest,
  SubmitVoteRequest,
  UpdatePokerRoundDescriptionRequest,
  UpdatePokerRoundLabelRequest,
  Visibility,
} from '@/src/services/api/wayd.schemas'

export interface UpdatePokerSessionRequest {
  name: string
  estimationScaleId: string
}

export const pokerSessionsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getPokerSessions: builder.query<
      PokerSessionListDto[],
      PokerSessionStatus | undefined
    >({
      queryFn: (status) =>
        fromApi(() => pokerSessionsGetList({ status: status })),
      providesTags: () => [{ type: QueryTags.PokerSession, id: 'LIST' }],
    }),

    /** The sessions one host holds, such as an intake desk's, newest first. */
    getHostedPokerSessions: builder.query<
      PokerSessionListDto[],
      { hostKind: PokerSessionHostKind; hostId: string }
    >({
      queryFn: ({ hostKind, hostId }) =>
        fromApi(() =>
          pokerSessionsGetList({
            hostKind: hostKind,
            hostId: hostId,
          }),
        ),
      providesTags: () => [{ type: QueryTags.PokerSession, id: 'LIST' }],
    }),

    getPokerSession: builder.query<PokerSessionDetailsDto, string>({
      queryFn: (idOrKey: string) =>
        fromApi(() => pokerSessionsGetSession(idOrKey)),
      providesTags: (result) => [
        { type: QueryTags.PokerSession, id: result?.key },
        { type: QueryTags.PokerSessionRound, id: result?.key },
      ],
    }),

    createPokerSession: builder.mutation<
      ObjectIdAndKey,
      CreatePokerSessionRequest
    >({
      queryFn: (request) => fromApi(() => pokerSessionsCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PokerSession, id: 'LIST' },
      ]),
    }),

    updatePokerSession: builder.mutation<
      void,
      { id: string; key: number; request: UpdatePokerSessionRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => pokerSessionsUpdate(id, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
        { type: QueryTags.PokerSessionRound, id: arg.key },
      ]),
    }),

    deletePokerSession: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => pokerSessionsDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PokerSession, id: 'LIST' },
      ]),
    }),

    completePokerSession: builder.mutation<void, { id: string; key: number }>({
      queryFn: ({ id }) => fromApi(() => pokerSessionsComplete(id)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
      ]),
    }),

    addPokerRound: builder.mutation<
      PokerRoundDto,
      { sessionId: string; sessionKey: number; request: AddPokerRoundRequest }
    >({
      queryFn: ({ sessionId, request }) =>
        fromApi(() => pokerSessionsAddRound(sessionId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: arg.sessionKey },
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    removePokerRound: builder.mutation<
      void,
      { sessionId: string; roundId: string; sessionKey: number }
    >({
      queryFn: ({ sessionId, roundId }) =>
        fromApi(() => pokerSessionsRemoveRound(sessionId, roundId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: arg.sessionKey },
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    revealPokerRound: builder.mutation<
      void,
      { sessionId: string; roundId: string; sessionKey: number }
    >({
      queryFn: ({ sessionId, roundId }) =>
        fromApi(() => pokerSessionsRevealRound(sessionId, roundId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    resetPokerRound: builder.mutation<
      void,
      { sessionId: string; roundId: string; sessionKey: number }
    >({
      queryFn: ({ sessionId, roundId }) =>
        fromApi(() => pokerSessionsResetRound(sessionId, roundId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    setPokerRoundConsensus: builder.mutation<
      void,
      {
        sessionId: string
        roundId: string
        sessionKey: number
        request: SetConsensusRequest
      }
    >({
      queryFn: ({ sessionId, roundId, request }) =>
        fromApi(() => pokerSessionsSetConsensus(sessionId, roundId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    /**
     * Publishes one accepted round, or every unpublished accepted round when
     * no round is named, to the records they estimate. Succeeds even when a
     * record's area refuses: each returned round's `publication` says which.
     */
    publishPokerRounds: builder.mutation<
      PokerRoundDto[],
      { sessionId: string; sessionKey: number; roundId?: string }
    >({
      queryFn: ({ sessionId, roundId }) =>
        fromApi(async () =>
          roundId
            ? [await pokerSessionsPublishRound(sessionId, roundId)]
            : await pokerSessionsPublishRounds(sessionId),
        ),
      // A published round changes its request's estimate, and with it the
      // desk's unestimated count.
      invalidatesTags: unlessRefused([
        QueryTags.PokerSessionRound,
        QueryTags.IntakeRequest,
        QueryTags.IntakeRequestEstimate,
        QueryTags.IntakeDesk,
      ]),
    }),

    submitPokerVote: builder.mutation<
      void,
      {
        sessionId: string
        roundId: string
        sessionKey: number
        request: SubmitVoteRequest
      }
    >({
      queryFn: ({ sessionId, roundId, request }) =>
        fromApi(() => pokerSessionsSubmitVote(sessionId, roundId, request)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    withdrawPokerVote: builder.mutation<
      void,
      { sessionId: string; roundId: string; sessionKey: number }
    >({
      queryFn: ({ sessionId, roundId }) =>
        fromApi(() => pokerSessionsWithdrawVote(sessionId, roundId)),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    updatePokerRoundLabel: builder.mutation<
      void,
      {
        sessionId: string
        roundId: string
        sessionKey: number
        request: UpdatePokerRoundLabelRequest
      }
    >({
      queryFn: ({ sessionId, roundId, request }) =>
        fromApi(() =>
          pokerSessionsUpdateRoundLabel(sessionId, roundId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    updatePokerRoundDescription: builder.mutation<
      void,
      {
        sessionId: string
        roundId: string
        sessionKey: number
        request: UpdatePokerRoundDescriptionRequest
      }
    >({
      queryFn: ({ sessionId, roundId, request }) =>
        fromApi(() =>
          pokerSessionsUpdateRoundDescription(sessionId, roundId, request),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    focusPokerRound: builder.mutation<
      void,
      {
        sessionId: string
        sessionKey: number
        /** The round to show followers, or undefined for the round in play. */
        roundId: string | undefined
      }
    >({
      queryFn: ({ sessionId, roundId }) =>
        fromApi(() =>
          pokerSessionsFocusRound(sessionId, {
            roundId,
          }),
        ),
      // The facilitator's own screen moves at once. The refetch that follows
      // settles it against any older read of the session still in flight,
      // which would otherwise put the previous round back.
      onQueryStarted: async (
        { sessionKey, roundId },
        { dispatch, getState, queryFulfilled },
      ) => {
        const patches = setCachedFocusedRound(
          dispatch,
          getState(),
          sessionKey,
          roundId,
        )
        try {
          await queryFulfilled
        } catch {
          patches.forEach((patch) => patch.undo())
        }
      },
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSessionRound, id: arg.sessionKey },
      ]),
    }),

    getPokerSessionInvitedTeamMembers: builder.query<
      EmployeeNavigationDto[],
      { sessionId: string; teamId: string }
    >({
      queryFn: ({ sessionId, teamId }) =>
        fromApi(() => pokerSessionsGetInvitedTeamMembers(sessionId, teamId)),
      // The session mutations invalidate this tag, so a changed invite refetches.
      providesTags: () => [{ type: QueryTags.PokerSession, id: 'LIST' }],
    }),

    setPokerSessionVisibility: builder.mutation<
      void,
      { id: string; key: number; visibility: Visibility }
    >({
      queryFn: ({ id, visibility }) =>
        fromApi(() =>
          pokerSessionsSetVisibility(id, {
            visibility,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
      ]),
    }),

    setPokerSessionFacilitators: builder.mutation<
      void,
      { id: string; key: number; employeeIds: string[] }
    >({
      queryFn: ({ id, employeeIds }) =>
        fromApi(() =>
          pokerSessionsSetFacilitators(id, {
            employeeIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
      ]),
    }),

    setPokerSessionInvitees: builder.mutation<
      void,
      { id: string; key: number; employeeIds: string[]; teamIds: string[] }
    >({
      queryFn: ({ id, employeeIds, teamIds }) =>
        fromApi(() =>
          pokerSessionsSetInvitees(id, {
            employeeIds,
            teamIds,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
      ]),
    }),

    joinPokerSession: builder.mutation<
      PokerSessionMemberDto,
      { id: string; key: number; isVoting?: boolean }
    >({
      queryFn: ({ id, isVoting = true }) =>
        fromApi(() => pokerSessionsJoin(id, { isVoting })),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
      ]),
    }),

    setPokerSessionVoting: builder.mutation<
      PokerSessionMemberDto,
      { id: string; key: number; isVoting: boolean }
    >({
      queryFn: ({ id, isVoting }) =>
        fromApi(() =>
          pokerSessionsSetVoting(id, {
            isVoting,
          }),
        ),
      invalidatesTags: unlessRefused((result, arg) => [
        { type: QueryTags.PokerSession, id: 'LIST' },
        { type: QueryTags.PokerSession, id: arg.key },
      ]),
    }),
  }),
})

type PokerSessionsApiState = Parameters<
  typeof pokerSessionsApi.util.selectInvalidatedBy
>[0]

/**
 * Writes the focused round into every cached copy of a session, so a screen
 * following the facilitator moves without waiting for a refetch.
 *
 * @returns The patches made, each of which can be undone.
 */
export const setCachedFocusedRound = (
  dispatch: ThunkDispatch<PokerSessionsApiState, unknown, UnknownAction>,
  state: PokerSessionsApiState,
  sessionKey: number,
  roundId: string | undefined,
): { undo: () => void }[] =>
  pokerSessionsApi.util
    .selectInvalidatedBy(state, [
      { type: QueryTags.PokerSessionRound, id: sessionKey },
    ])
    .filter((entry) => entry.endpointName === 'getPokerSession')
    .map((entry) =>
      dispatch(
        pokerSessionsApi.util.updateQueryData(
          'getPokerSession',
          entry.originalArgs,
          (draft) => {
            draft.focusedRoundId = roundId
          },
        ),
      ),
    )

export const {
  useGetPokerSessionsQuery,
  useGetPokerSessionQuery,
  useGetHostedPokerSessionsQuery,
  usePublishPokerRoundsMutation,
  useCreatePokerSessionMutation,
  useUpdatePokerSessionMutation,
  useDeletePokerSessionMutation,
  useCompletePokerSessionMutation,
  useAddPokerRoundMutation,
  useRemovePokerRoundMutation,
  useRevealPokerRoundMutation,
  useResetPokerRoundMutation,
  useSetPokerRoundConsensusMutation,
  useSubmitPokerVoteMutation,
  useWithdrawPokerVoteMutation,
  useUpdatePokerRoundLabelMutation,
  useUpdatePokerRoundDescriptionMutation,
  useFocusPokerRoundMutation,
  useGetPokerSessionInvitedTeamMembersQuery,
  useSetPokerSessionVisibilityMutation,
  useSetPokerSessionFacilitatorsMutation,
  useSetPokerSessionInviteesMutation,
  useJoinPokerSessionMutation,
  useSetPokerSessionVotingMutation,
} = pokerSessionsApi
