import { apiSlice } from '../apiSlice'
import { fromApi, unlessRefused } from '../from-api'
import { QueryTags } from '../query-tags'
import {
  FeatureFlagDto,
  FeatureFlagModuleDto,
  ToggleFeatureFlagRequest,
} from '@/src/services/api/wayd.schemas'
import {
  featureFlagsFeatureFlags,
  featureFlagsModules,
  featureFlagsToggle,
} from '@/src/services/api/feature-flags'

export const featureFlagsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getFeatureFlags: builder.query<FeatureFlagDto[], void>({
      queryFn: () => fromApi(() => featureFlagsFeatureFlags()),
      providesTags: (result) =>
        result
          ? [
              QueryTags.FeatureFlag,
              ...result.map(({ id }) => ({
                type: QueryTags.FeatureFlag as const,
                id,
              })),
            ]
          : [QueryTags.FeatureFlag],
    }),
    getFeatureFlagModules: builder.query<FeatureFlagModuleDto[], void>({
      queryFn: () => fromApi(() => featureFlagsModules()),
    }),
    toggleFeatureFlag: builder.mutation<void, ToggleFeatureFlagRequest>({
      queryFn: (request) =>
        fromApi(() => featureFlagsToggle(request.id, request)),
      // Show the new state as soon as the request starts, so the switch does
      // not snap back until the refetch lands. Rolled back on failure.
      onQueryStarted: async (request, { dispatch, queryFulfilled }) => {
        const patch = dispatch(
          featureFlagsApi.util.updateQueryData(
            'getFeatureFlags',
            undefined,
            (draft) => {
              const flag = draft.find((f) => f.id === request.id)
              if (flag) flag.isEnabled = request.isEnabled
            },
          ),
        )
        try {
          await queryFulfilled
        } catch {
          patch.undo()
        }
      },
      invalidatesTags: unlessRefused((_result, { id }) => [
        { type: QueryTags.FeatureFlag, id },
        QueryTags.FeatureFlag,
        QueryTags.ClientFeatureFlag,
      ]),
    }),
  }),
})

export const {
  useGetFeatureFlagsQuery,
  useGetFeatureFlagModulesQuery,
  useToggleFeatureFlagMutation,
} = featureFlagsApi
