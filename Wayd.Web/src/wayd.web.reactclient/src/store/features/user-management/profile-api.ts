import {
  profileChangePassword,
  profileGet,
  profileGetHomeLayout,
  profileGetPreferences,
  profileUpdateHomeLayout,
  profileUpdatePreferences,
} from '@/src/services/api/profile'
import { apiSlice } from '../apiSlice'
import {
  ChangePasswordRequest,
  HomeLayoutResponse,
  UpdateHomeLayoutRequest,
  UserDetailsDto,
  UserPreferencesDto,
} from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'
import { fromApi, unlessRefused } from '../from-api'

// Note: permissions are no longer fetched via a separate endpoint — they're
// embedded as claims in the Wayd JWT and decoded by AuthProvider. The old
// getUserPermissions query was removed as part of PR 3.2.
export const profileApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getProfile: builder.query<UserDetailsDto, void>({
      queryFn: () => fromApi(() => profileGet()),
      providesTags: [QueryTags.Profile],
    }),
    getUserPreferences: builder.query<UserPreferencesDto, void>({
      queryFn: () => fromApi(() => profileGetPreferences()),
      providesTags: () => [{ type: QueryTags.UserPreferences, id: 'USER' }],
    }),
    updateUserPreferences: builder.mutation<void, UserPreferencesDto>({
      queryFn: (preferences) =>
        fromApi(() => profileUpdatePreferences(preferences)),
      invalidatesTags: unlessRefused([
        { type: QueryTags.UserPreferences, id: 'USER' },
      ]),
    }),
    getHomeLayout: builder.query<HomeLayoutResponse, void>({
      queryFn: () => fromApi(() => profileGetHomeLayout()),
      providesTags: () => [QueryTags.HomeLayout],
    }),
    updateHomeLayout: builder.mutation<null, UpdateHomeLayoutRequest>({
      queryFn: (request) => fromApi(() => profileUpdateHomeLayout(request)),
      // The page already shows the new layout while the drawer is open; patching
      // the cache keeps it there between the drawer closing and the refetch,
      // rather than flashing the old one. Rolled back on failure.
      onQueryStarted: async (request, { dispatch, queryFulfilled }) => {
        const patchCache = () =>
          dispatch(
            profileApi.util.updateQueryData(
              'getHomeLayout',
              undefined,
              (draft) => {
                draft.widgets = request.widgets.map((w) => ({
                  ...w,
                  settings: w.settings ?? {},
                }))
                draft.mutedTiles = request.mutedTiles ?? []
              },
            ),
          )
        const patch = patchCache()
        try {
          await queryFulfilled
          // An earlier save's refetch may have landed since the patch and put
          // the cache back to what the server held before this save.
          patchCache()
        } catch {
          patch.undo()
        }
      },
      invalidatesTags: unlessRefused([QueryTags.HomeLayout]),
    }),
    changePassword: builder.mutation<void, ChangePasswordRequest>({
      queryFn: (args) => fromApi(() => profileChangePassword(args)),
    }),
  }),
})

export const {
  useGetProfileQuery,
  useGetUserPreferencesQuery,
  useUpdateUserPreferencesMutation,
  useGetHomeLayoutQuery,
  useUpdateHomeLayoutMutation,
  useChangePasswordMutation,
} = profileApi
