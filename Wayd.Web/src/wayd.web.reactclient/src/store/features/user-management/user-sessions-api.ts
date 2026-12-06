import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  authGetSessions,
  authLogoutAll,
  authRevokeSession,
} from '@/src/services/api/auth'
import { UserSessionResponse } from '@/src/services/api/wayd.schemas'
import { getAuthRefreshToken } from '@/src/services/auth-storage'

export const userSessionsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    // The caller's own refresh token is sent so the server can mark which row is this
    // device. It never leaves for any other purpose, and the response carries no tokens.
    getMySessions: builder.query<UserSessionResponse[], void>({
      queryFn: () =>
        fromApi(() =>
          authGetSessions({
            refreshToken: getAuthRefreshToken() ?? undefined,
          }),
        ),
      providesTags: [{ type: QueryTags.UserSessions, id: 'LIST' }],
    }),
    revokeSession: builder.mutation<void, string>({
      queryFn: (sessionId) => fromApi(() => authRevokeSession(sessionId)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.UserSessions, id: 'LIST' },
      ]),
    }),
    revokeAllSessions: builder.mutation<void, void>({
      queryFn: () => fromApi(() => authLogoutAll()),
      invalidatesTags: unlessRefused([
        { type: QueryTags.UserSessions, id: 'LIST' },
      ]),
    }),
  }),
})

export const {
  useGetMySessionsQuery,
  useRevokeSessionMutation,
  useRevokeAllSessionsMutation,
} = userSessionsApi
