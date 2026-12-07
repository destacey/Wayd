import { apiSlice } from './apiSlice'
import { fromApi } from './from-api'
import { QueryTags } from './query-tags'
import { ClientFeatureFlagDto } from '@/src/services/api/wayd.schemas'
import { featureFlagsGetEnabledFeatureFlags } from '@/src/services/api/feature-flags'

export const clientFeatureFlagsApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getClientFeatureFlags: builder.query<ClientFeatureFlagDto[], void>({
      queryFn: () => fromApi(() => featureFlagsGetEnabledFeatureFlags()),
      providesTags: [QueryTags.ClientFeatureFlag],
    }),
  }),
})

export const { useGetClientFeatureFlagsQuery } = clientFeatureFlagsApi
