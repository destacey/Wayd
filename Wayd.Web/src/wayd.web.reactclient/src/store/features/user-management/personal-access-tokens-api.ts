import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'
import {
  PersonalAccessTokenDto,
  CreatePersonalAccessTokenResult,
  CreatePersonalAccessTokenRequest,
  UpdatePersonalAccessTokenRequest,
} from '@/src/services/api/wayd.schemas'
import {
  personalAccessTokensCreate,
  personalAccessTokensDelete,
  personalAccessTokensGetMyTokens,
  personalAccessTokensRevoke,
  personalAccessTokensUpdate,
} from '@/src/services/api/personal-access-tokens'

export const personalAccessTokensApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getMyPersonalAccessTokens: builder.query<PersonalAccessTokenDto[], void>({
      queryFn: () => fromApi(() => personalAccessTokensGetMyTokens()),
      providesTags: (result) =>
        result
          ? [
              ...result.map(({ id }) => ({
                type: QueryTags.PersonalAccessTokens as const,
                id,
              })),
              { type: QueryTags.PersonalAccessTokens, id: 'LIST' },
            ]
          : [{ type: QueryTags.PersonalAccessTokens, id: 'LIST' }],
    }),
    createPersonalAccessToken: builder.mutation<
      CreatePersonalAccessTokenResult,
      CreatePersonalAccessTokenRequest
    >({
      queryFn: (request) => fromApi(() => personalAccessTokensCreate(request)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PersonalAccessTokens, id: 'LIST' },
      ]),
    }),
    updatePersonalAccessToken: builder.mutation<
      void,
      { id: string; request: UpdatePersonalAccessTokenRequest }
    >({
      queryFn: ({ id, request }) =>
        fromApi(() => personalAccessTokensUpdate(id, request)),
      invalidatesTags: unlessRefused((result, { id }) => [
        { type: QueryTags.PersonalAccessTokens, id },
        { type: QueryTags.PersonalAccessTokens, id: 'LIST' },
      ]),
    }),
    revokePersonalAccessToken: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => personalAccessTokensRevoke(id)),
      invalidatesTags: unlessRefused((result, id) => [
        { type: QueryTags.PersonalAccessTokens, id },
        { type: QueryTags.PersonalAccessTokens, id: 'LIST' },
      ]),
    }),
    deletePersonalAccessToken: builder.mutation<void, string>({
      queryFn: (id) => fromApi(() => personalAccessTokensDelete(id)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.PersonalAccessTokens, id: 'LIST' },
      ]),
    }),
  }),
})

export const {
  useGetMyPersonalAccessTokensQuery,
  useCreatePersonalAccessTokenMutation,
  useUpdatePersonalAccessTokenMutation,
  useRevokePersonalAccessTokenMutation,
  useDeletePersonalAccessTokenMutation,
} = personalAccessTokensApi
