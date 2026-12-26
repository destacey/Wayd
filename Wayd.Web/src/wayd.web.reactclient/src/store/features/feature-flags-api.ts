import { apiSlice } from './apiSlice'
import { fromApi } from './from-api'
import { QueryTags } from './query-tags'
import { ClientFeatureFlagDto } from '@/src/services/api/wayd.schemas'
import { featureFlagsGetEnabledFeatureFlags } from '@/src/services/api/feature-flags'

const BUSINESS_ORGANIZATIONS_FLAG = 'business-organizations'

const isOn = (flags: ClientFeatureFlagDto[], name: string) =>
  flags.some((flag) => flag.name === name && flag.isEnabled)

export const clientFeatureFlagsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getClientFeatureFlags: builder.query<ClientFeatureFlagDto[], void>({
      queryFn: () => fromApi(() => featureFlagsGetEnabledFeatureFlags()),
      providesTags: [QueryTags.ClientFeatureFlag],
      // The server names a team's owner only while business organizations are on,
      // so teams read before the flag changed are wrong about it. Compared here,
      // where a toggle, a module change and the poll all arrive.
      onQueryStarted: async (
        _,
        { dispatch, getCacheEntry, queryFulfilled },
      ) => {
        const before = getCacheEntry().data
        try {
          const { data: after } = await queryFulfilled
          if (
            before &&
            isOn(before, BUSINESS_ORGANIZATIONS_FLAG) !==
              isOn(after, BUSINESS_ORGANIZATIONS_FLAG)
          ) {
            dispatch(
              apiSlice.util.invalidateTags([
                QueryTags.Team,
                QueryTags.FunctionalOrganizationChart,
                QueryTags.RecordOwner,
              ]),
            )
          }
        } catch {
          // A failed load leaves the known flags as they were.
        }
      },
    }),
  }),
})

export const { useGetClientFeatureFlagsQuery } = clientFeatureFlagsApi
