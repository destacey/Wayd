import { healthChecksGetStatuses } from '@/src/services/api/health-checks'
import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'
import { HealthStatusDto } from '@/src/services/api/wayd.schemas'
import { QueryTags } from '../query-tags'

export const healthChecksApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getHealthStatuses: builder.query<HealthStatusDto[], void>({
      queryFn: () => fromApi(() => healthChecksGetStatuses()),
      providesTags: () => [
        { type: QueryTags.HealthChecksStatusOptions, id: 'LIST' },
      ],
    }),
  }),
})

export const { useGetHealthStatusesQuery } = healthChecksApi
