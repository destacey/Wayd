import {
  deliveryOverviewGetDeliveryOverview,
  deliveryOverviewGetRecentDeliveryEvents,
} from '@/src/services/api/delivery-overview'
import {
  DeliveryOverviewDto,
  RecentDeliveryEventDto,
} from '@/src/services/api/wayd.schemas'
import { apiSlice } from '../apiSlice'
import { QueryTags } from '../query-tags'
import { fromApi } from '../from-api'
import dayjs from 'dayjs'
import { toInstant } from '@/src/utils/instant'

/**
 * `YYYY-MM-DD` strings rather than `Date`s: query arguments become the Redux cache key, and a `Date`
 * there is non-serializable — the store logs an error for every one. The generated client wants
 * `Date`s, so the conversion happens in the queryFn instead.
 *
 * Both are days in the viewer's zone, which is sent along: versions ship at moments, so the server needs
 * the zone to know which day each one fell on.
 */
export interface GetDeliveryOverviewRequest {
  from: string
  to: string
  productId?: string
}

export const deliveryOverviewApi = apiSlice.injectEndpoints({
  endpoints: (builder) => ({
    /**
     * Version activity over one window, for a product subtree or the whole catalog.
     *
     * Tagged against versions rather than deployments: this measures what was cut and shipped, so
     * recording a deployment cannot move it. Also against the product lists: it has a row, by name,
     * for every product in the catalog subtree, so creating, deleting, renaming or moving one changes it.
     */
    getDeliveryOverview: builder.query<
      DeliveryOverviewDto,
      GetDeliveryOverviewRequest
    >({
      queryFn: (request) =>
        fromApi(() =>
          deliveryOverviewGetDeliveryOverview({
            // Local midnight, not `new Date('YYYY-MM-DD')`, which is UTC midnight and so the previous
            // day anywhere west of Greenwich.
            from: toInstant(dayjs(request.from)),
            to: toInstant(dayjs(request.to)),
            productId: request.productId,
            timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone,
          }),
        ),
      providesTags: () => [
        { type: QueryTags.Version, id: 'LIST' },
        { type: QueryTags.Product, id: 'LIST' },
      ],
    }),

    /**
     * What has happened to versions and packages lately.
     *
     * Tagged against versions and packages both, since either changing reorders the feed, and against
     * the product lists, since each event names its product.
     */
    getRecentDeliveryEvents: builder.query<
      RecentDeliveryEventDto[],
      { take?: number; productId?: string } | undefined
    >({
      queryFn: (request = {}) =>
        fromApi(() =>
          deliveryOverviewGetRecentDeliveryEvents({
            take: request.take,
            productId: request.productId,
          }),
        ),
      providesTags: () => [
        { type: QueryTags.Version, id: 'LIST' },
        { type: QueryTags.ReleasePackage, id: 'LIST' },
        { type: QueryTags.Product, id: 'LIST' },
      ],
    }),
  }),
})

export const { useGetDeliveryOverviewQuery, useGetRecentDeliveryEventsQuery } =
  deliveryOverviewApi
