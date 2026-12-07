import { apiSlice } from '../apiSlice'
import { fromApi } from '../from-api'
import { QueryTags } from '../query-tags'
import { TimeZoneDto } from '@/src/services/api/wayd.schemas'
import { timeZonesGetTimeZones } from '@/src/services/api/time-zones'

export const timeZonesApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    getTimeZones: builder.query<TimeZoneDto[], void>({
      queryFn: () => fromApi(() => timeZonesGetTimeZones()),
      providesTags: [QueryTags.TimeZone],
      // The list only changes with a server release.
      keepUnusedDataFor: 60 * 60,
    }),
  }),
})

export const { useGetTimeZonesQuery } = timeZonesApi
